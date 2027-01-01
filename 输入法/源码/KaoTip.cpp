#undef _WIN32_WINNT
#define _WIN32_WINNT 0x0A00
#define WINVER 0x0A00
#define UNICODE
#define _UNICODE
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <msctf.h>
#include <ole2.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>
#include <string.h>
#include <initguid.h>
// This SDK predates the declaration of ITfTextInputProcessorEx.
struct ProcessorEx : ITfTextInputProcessor {
    virtual HRESULT STDMETHODCALLTYPE ActivateEx(ITfThreadMgr*,TfClientId,DWORD)=0;
};
static const GUID ProcessorExId={0x6e4e2102,0xf9cd,0x433d,{0xb4,0x96,0x30,0x3c,0xe0,0x3a,0x65,0x07}};
extern "C" void __cxa_pure_virtual(){abort();}

static const CLSID ClassId={0x3df4d940,0x0a1f,0x438b,{0xb6,0x23,0xf5,0x69,0x06,0x14,0x4e,0x8b}};
static const GUID Profile={0x1b3c7989,0x1a9c,0x4883,{0x97,0xdb,0xb5,0x75,0xc1,0x4c,0xa8,0xaf}};
static const GUID Immersive={0x13a016df,0x560b,0x46cd,{0x94,0x7a,0x4c,0x3a,0xf1,0xe0,0xe3,0x5d}};
static const GUID TrayCap={0x25504fb4,0x7bab,0x4bc1,{0x9c,0x69,0xcf,0x81,0x89,0x0f,0x0e,0xf5}};
static const wchar_t Title[]=L"颜文字口袋";
static const wchar_t ClassPath[]=L"SOFTWARE\\Classes\\CLSID\\{3DF4D940-0A1F-438B-B623-F56906144E8B}";
static const wchar_t WindowName[]=L"KaoPocket.Candidates.3df4d940";
static HINSTANCE instance;
static LONG objects;
constexpr int pageSize=5;
struct Entry { const wchar_t *text,*label; };
struct Lookup { const char* code; unsigned offset,count; };
struct Blush {const wchar_t *left,*right;};
struct Theme {const char* code;unsigned long long mask;};
struct Gesture {
    const wchar_t *label,*left,*right;
    const wchar_t* const* expressions;
    unsigned expressionCount;
    const Blush* cheeks;
    unsigned cheekCount;
};
#include "dict.inc"
#include "Personal.h"

struct Search {
    char code[33]={};
    bool flypy=false;
    int length=0,selected=0,count=0;
    unsigned short list[_countof(entries)]={};
    bool generated=false,learn=true;
    static constexpr int batch=10;
    wchar_t samples[batch][64]={};
    Entry choices[batch]={};
    wchar_t previous[2*batch][321]={};
    unsigned state=0;
    unsigned long long theme=0;
    int poolCount=0;
    unsigned next(unsigned bound){
        if(!state){
            LARGE_INTEGER tick;
            QueryPerformanceCounter(&tick);
            state=(tick.LowPart^GetCurrentThreadId())|1u;
        }
        state^=state<<13;state^=state>>17;state^=state<<5;
        return state%bound;
    }
    PersonalList stars,recent;
    enum View { Normal,Stars,Recent,Maker } view=Normal;
    bool record=true;
    int* preference=nullptr;
    ~Search(){freeList(preference);}
    static int faceId(const wchar_t* text){
        wchar_t normalized[514];int n=0;
        for(auto p=text;*p;p++){
            if(*p=='\n'&&(p==text||p[-1]!='\r'))normalized[n++]='\r';
            normalized[n++]=*p;
        }
        normalized[n]=0;
        int l=0,r=(int)_countof(byText);
        while(l<r){
            int mid=(l+r)/2;
            int cmp=wcscmp(entries[byText[mid]].text,normalized);
            if(!cmp)return byText[mid];
            if(cmp<0)l=mid+1;else r=mid;
        }
        return -1;
    }
    void readLists(){
        stars.read(L"stars");recent.read(L"recent");
        if(!learn||(!stars.count&&!recent.count)){
            freeList(preference);preference=nullptr;return;
        }
        if(!preference)preference=(int*)allocateList(sizeof(int)*_countof(entries));
        if(!preference)return;
        memset(preference,0,sizeof(int)*_countof(entries));
        auto rank=[&](const PersonalList& data,int start){
            for(int i=0;i<data.count;i++){
                int id=faceId(data.item[i]);
                if(id>=0&&!preference[id])preference[id]=start+i;
            }
        };
        rank(recent,1);rank(stars,1+recent.count);
    }
    void promote(){
        if(!learn||!preference)return;
        int best=0,score=INT_MAX;
        for(int i=0;i<count;i++){
            int r=preference[list[i]];
            if(r&&r<score){best=i;score=r;if(r==1)break;}
        }
        if(best){
            auto item=list[best];memmove(list+1,list,best*sizeof(*list));list[0]=item;
        }
    }
    void personal(View v){
        view=v;generated=false;selected=0;
        count=v==Stars?stars.count:v==Recent?recent.count:1;
    }
    bool repeated(const wchar_t* s,int n,int prior) const{
        for(int i=0;i<n;i++)if(!wcscmp(choices[i].text,s))return true;
        for(int i=0;i<prior;i++)if(!wcscmp(previous[i],s))return true;
        return false;
    }
    void generate(){
        static_assert(_countof(actions)>=batch&&_countof(actions)<=64,"Unexpected gesture count");
        count=selected=0;generated=true;
        if(poolCount){
            // Random start plus a bounded walk always terminates even for tiny dictionaries.
            for(int i=0;i<poolCount&&i<batch;i++){
                int pos=i+next(poolCount-i);
                auto tmp=list[pos];list[pos]=list[i];list[i]=tmp;
            }
            for(int prior=2*batch;prior>=0&&count<batch;prior-=batch){
                for(int j=0;j<poolCount&&count<batch;++j){
                    const auto& item=entries[list[j]];
                    if(!repeated(item.text,count,prior))choices[count++]=item;
                }
            }
        }else{
            unsigned pool[_countof(actions)],size=0;
            for(unsigned i=0;i<_countof(actions);++i)if(!theme||(theme&(1ULL<<i)))pool[size++]=i;
            for(int i=0;i<batch;i++){
                unsigned k=i%size,pos=k+next(size-k);
                auto id=pool[pos];pool[pos]=pool[k];pool[k]=id;
                const auto& a=actions[id];
                unsigned n=a.cheekCount*a.expressionCount,first=next(n);
                for(int prior=2*batch;prior>=0&&count==i;prior-=batch){
                    for(unsigned j=0;j<n;j++){
                        unsigned r=(first+j)%n;
                        const auto& blush=a.cheeks[r%a.cheekCount];
                        swprintf(samples[i],_countof(samples[i]),L"%ls%ls%ls%ls%ls",
                            a.left,blush.left,a.expressions[r/a.cheekCount],blush.right,a.right);
                        if(!repeated(samples[i],i,prior)){
                            choices[i]={samples[i],a.label};count++;break;
                        }
                    }
                }
            }
        }
        memmove(previous+batch,previous,batch*sizeof(previous[0]));
        for(int i=0;i<batch;i++)wcscpy(previous[i],i<count?choices[i].text:L"");
    }
    void lookup(const char* query,bool random){
        unsigned char seen[(_countof(entries)+7)/8]={};
        for(int exact=1;exact>=0;--exact){
            for(int mode=flypy?1:0;mode>=0;--mode){
                char key[34];strcpy(key,mode?"@":"");strcat(key,query);
                unsigned len=(unsigned)strlen(key);
                if(random){
                    for(const auto& t:themes)if(!strcmp(t.code,key)){theme=t.mask;return;}
                }
                unsigned lo=0,hi=_countof(table);
                while(lo<hi){
                    unsigned mid=(lo+hi)/2;
                    if(strcmp(table[mid].code,key)<0)lo=mid+1;else hi=mid;
                }
                for(unsigned j=lo;j<_countof(table);j++){
                    const auto& row=table[j];
                    if(exact?strcmp(row.code,key):strncmp(row.code,key,len))break;
                    for(unsigned i=0;i<row.count;i++){
                        auto item=hits[row.offset+i];
                        unsigned bit=1u<<(item%8);
                        if(!(seen[item/8]&bit)){
                            list[count++]=item;seen[item/8]|=bit;
                        }
                    }
                    if(exact)break;
                }
            }
            if(count)break;
        }
    }
    void refresh() {
        count=selected=poolCount=0;theme=0;generated=false;view=Normal;
        if(!length)return;
        if(!strcmp(code,"shoucang")||(flypy&&!strcmp(code,"uzch"))){personal(Stars);return;}
        if(!strcmp(code,"zuijin")||(flypy&&!strcmp(code,"zvjb"))){personal(Recent);return;}
        if(!strcmp(code,"shengchengqi")||(flypy&&!strcmp(code,"ugigqi"))){personal(Maker);return;}
        const char* suffix=!strncmp(code,"suiji",5)?code+5:flypy&&!strncmp(code,"svji",4)?code+4:nullptr;
        if(suffix){
            if(*suffix){
                lookup(suffix,true);
                if(!theme&&!count)return;
                if(!theme)poolCount=count;
            }
            generate();return;
        }
        lookup(code,false);
        if(count!=(int)_countof(entries))promote();
    }
    void reset() {SecureZeroMemory(code,sizeof(code));length=count=selected=0;generated=false;view=Normal;}
    void type(char c) {if(length<32){code[length++]=c;code[length]=0;refresh();}}
    void back() {if(length){code[--length]=0;refresh();}}
    int first() const {return selected/pageSize*pageSize;}
    void move(int delta) { if(count)selected=(selected+count+delta)%count; }
    void page(int step) {
        int n=first()+pageSize*step;
        selected=n<0&&count?(count-1)/pageSize*pageSize:n>=count?0:n;
    }
    Entry at(int i) const {
        if(view==Stars)return {stars.item[i],L"收藏"};
        if(view==Recent)return {recent.item[i],L"最近"};
        if(view==Maker)return {L"打开颜文字生成器",L"面板"};
        return generated?choices[i]:entries[list[i]];
    }
};

struct Lifetime {
    LONG refs=1;
    Lifetime(){InterlockedIncrement(&objects);}
    ~Lifetime(){InterlockedDecrement(&objects);}
    static void* operator new(size_t bytes) noexcept {return HeapAlloc(GetProcessHeap(),HEAP_ZERO_MEMORY,bytes);}
    static void operator delete(void* p) noexcept {HeapFree(GetProcessHeap(),0,p);}
};
#define REFCOUNT \
    ULONG STDMETHODCALLTYPE AddRef() override {return InterlockedIncrement(&refs);} \
    ULONG STDMETHODCALLTYPE Release() override {ULONG n=InterlockedDecrement(&refs); if(!n)delete this;return n;}

struct Edit final : ITfEditSession,Lifetime {
    ITfContext* context;
    const wchar_t* text;
    RECT caret{};
    HWND owner=nullptr;
    Edit(ITfContext* c,const wchar_t* s):context(c),text(s) {context->AddRef();}
    ~Edit(){context->Release();}
    REFCOUNT
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(riid!=IID_IUnknown && riid!=__uuidof(ITfEditSession))return E_NOINTERFACE;
        *out=static_cast<ITfEditSession*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE DoEditSession(TfEditCookie ec) override {
        if(text){
            ITfInsertAtSelection* insert=nullptr;
            HRESULT hr=context->QueryInterface(IID_PPV_ARGS(&insert));
            if(FAILED(hr))return hr;
            ITfRange* written=nullptr;
            hr=insert->InsertTextAtSelection(ec,0,text,(LONG)wcslen(text),&written);
            if(written){
                if(SUCCEEDED(hr) && SUCCEEDED(written->Collapse(ec,TF_ANCHOR_END))){
                    TF_SELECTION after{written,{TF_AE_NONE,FALSE}};
                    context->SetSelection(ec,1,&after);
                }
                written->Release();
            }
            insert->Release();return hr;
        }
        ITfContextView* view=nullptr;
        HRESULT hr=context->GetActiveView(&view);
        if(FAILED(hr) || !view)return E_FAIL;
        view->GetWnd(&owner);
        TF_SELECTION s{}; ULONG n=0;
        hr=context->GetSelection(ec,TF_DEFAULT_SELECTION,1,&s,&n);
        if(SUCCEEDED(hr)&&n&&s.range){
            BOOL clipped=FALSE;
            hr=view->GetTextExt(ec,s.range,&caret,&clipped);
            s.range->Release();
        } else hr=E_FAIL;
        view->Release();return hr;
    }
    HRESULT run(TfClientId id) {
        HRESULT result=E_FAIL;
        HRESULT hr=context->RequestEditSession(id,this,TF_ES_SYNC|(text?TF_ES_READWRITE:TF_ES_READ),&result);
        return FAILED(hr)?hr:result;
    }
};

struct Service final:ProcessorEx,ITfKeyEventSink,ITfThreadMgrEventSink,Lifetime {
    ITfThreadMgr* mgr=nullptr;
    ITfContext* ctx=nullptr;
    TfClientId id=0;
    DWORD cookie=TF_INVALID_COOKIE;
    bool advised=false,failed=false,listError=false,panelError=false;
    Search search;
    HWND win=nullptr;
    int dpi=96;
    bool down[256]={};
    REFCOUNT
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** result) override {
        if(!result)return E_POINTER;
        *result=nullptr;
        if(iid==IID_IUnknown||iid==__uuidof(ITfTextInputProcessor))*result=static_cast<ITfTextInputProcessor*>(this);
        else if(iid==ProcessorExId)*result=static_cast<ProcessorEx*>(this);
        else if(iid==__uuidof(ITfKeyEventSink))*result=static_cast<ITfKeyEventSink*>(this);
        else if(iid==__uuidof(ITfThreadMgrEventSink))*result=static_cast<ITfThreadMgrEventSink*>(this);
        else return E_NOINTERFACE;
        AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE ActivateEx(ITfThreadMgr* tm,TfClientId client,DWORD flags) override {
        if(flags&(TF_TMAE_SECUREMODE|TF_TMAE_UIELEMENTENABLEDONLY))return S_OK;
        return Activate(tm,client);
    }
    HRESULT STDMETHODCALLTYPE Activate(ITfThreadMgr* tm,TfClientId client) override {
        if(!tm||mgr)return E_UNEXPECTED;
        mgr=tm;mgr->AddRef();id=client;
        ITfKeystrokeMgr* keys=nullptr;
        HRESULT hr=mgr->QueryInterface(IID_PPV_ARGS(&keys));
        if(SUCCEEDED(hr)){
            hr=keys->AdviseKeyEventSink(id,this,TRUE);keys->Release();
            advised=SUCCEEDED(hr);
        }
        ITfSource* source=nullptr;
        if(SUCCEEDED(hr))hr=mgr->QueryInterface(IID_PPV_ARGS(&source));
        if(SUCCEEDED(hr)){
            hr=source->AdviseSink(__uuidof(ITfThreadMgrEventSink),static_cast<ITfThreadMgrEventSink*>(this),&cookie);
            source->Release();
        }
        if(FAILED(hr))Deactivate();
        return hr;
    }
    HRESULT STDMETHODCALLTYPE Deactivate() override {
        clear();ZeroMemory(down,sizeof(down));
        if(!mgr)return S_OK;
        ITfThreadMgr* tm=mgr;mgr=nullptr;
        ITfSource* src=nullptr;
        if(cookie!=TF_INVALID_COOKIE && SUCCEEDED(tm->QueryInterface(IID_PPV_ARGS(&src)))){
            src->UnadviseSink(cookie);src->Release();
        }
        cookie=TF_INVALID_COOKIE;
        ITfKeystrokeMgr* keys=nullptr;
        if(advised && SUCCEEDED(tm->QueryInterface(IID_PPV_ARGS(&keys)))){
            keys->UnadviseKeyEventSink(id);keys->Release();
        }
        advised=false;tm->Release();return S_OK;
    }
    ~Service(){clear();}
    void clear(){
        if(win){
            HWND old=win;win=nullptr;
            NotifyWinEvent(EVENT_OBJECT_IME_HIDE,old,OBJID_WINDOW,CHILDID_SELF);
            DestroyWindow(old);
            UnregisterClassW(WindowName,instance);
        }
        failed=false;search.reset();
        if(ctx){auto c=ctx;ctx=nullptr;c->Release();}
    }
    HRESULT STDMETHODCALLTYPE OnSetFocus(BOOL yes) override {
        if(!yes){clear();ZeroMemory(down,sizeof(down));}return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnSetFocus(ITfDocumentMgr* a,ITfDocumentMgr* b) override {if(a!=b)clear();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnInitDocumentMgr(ITfDocumentMgr*) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE OnUninitDocumentMgr(ITfDocumentMgr*) override{return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPushContext(ITfContext* c) override {if(c!=ctx)clear();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPopContext(ITfContext* c) override {if(c==ctx)clear();return S_OK;}
    HRESULT STDMETHODCALLTYPE OnPreservedKey(ITfContext*,REFGUID,BOOL* eaten) override {*eaten=FALSE;return S_OK;}
    bool wants(ITfContext* c,WPARAM key) const {
        if(!c||key>255||GetKeyState(VK_CONTROL)<0||GetKeyState(VK_MENU)<0||
           GetKeyState(VK_LWIN)<0||GetKeyState(VK_RWIN)<0)return false;
        if(key>='A'&&key<='Z'){
            if(GetKeyState(VK_SHIFT)<0 || (GetKeyState(VK_CAPITAL)&1))return false;
            TF_STATUS status{};
            if(SUCCEEDED(c->GetStatus(&status))&&(status.dwDynamicFlags&TS_SD_READONLY))return false;
            HWND w=GetFocus();wchar_t name[64]={};
            if(w && GetClassNameW(w,name,64) && (!_wcsicmp(name,L"Edit")||!_wcsnicmp(name,L"RichEdit",8)) &&
                (GetWindowLongW(w,GWL_STYLE)&ES_PASSWORD))return false;
            return true;
        }
        if(!search.length || c!=ctx)return false;
        if(key==VK_F2)return search.count&&search.view!=Search::Maker&&GetKeyState(VK_SHIFT)>=0;
        if(key==VK_TAB)return search.generated&&GetKeyState(VK_SHIFT)>=0;
        return (key>='1'&&key<='5')||key==VK_SPACE||key==VK_RETURN||key==VK_ESCAPE||
            key==VK_BACK||key==VK_UP||key==VK_DOWN||key==VK_LEFT||key==VK_RIGHT||
            key==VK_PRIOR||key==VK_NEXT||key==VK_OEM_MINUS||key==VK_OEM_PLUS;
    }
    HRESULT STDMETHODCALLTYPE OnTestKeyDown(ITfContext* c,WPARAM k,LPARAM,BOOL* eat) override {
        *eat=wants(c,k);return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnTestKeyUp(ITfContext*,WPARAM k,LPARAM,BOOL* eat) override {
        *eat=k<256&&down[k];return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnKeyUp(ITfContext*,WPARAM k,LPARAM,BOOL* eat) override {
        *eat=k<256&&down[k];if(k<256)down[k]=false;return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnKeyDown(ITfContext* c,WPARAM k,LPARAM,BOOL* eat) override {
        if(ctx&&ctx!=c)clear();
        *eat=wants(c,k);
        if(!*eat)return S_OK;
        down[k]=true;failed=listError=panelError=false;
        if(!ctx){
            ctx=c;ctx->AddRef();
            DWORD mode=0,size=sizeof(mode);
            search.flypy=RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Flypy",
                RRF_RT_REG_DWORD,nullptr,&mode,&size)==ERROR_SUCCESS&&mode==1;
            size=sizeof(mode);
            search.learn=RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Learn",
                RRF_RT_REG_DWORD,nullptr,&mode,&size)!=ERROR_SUCCESS||mode!=0;
            size=sizeof(mode);
            search.record=RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"RecordRecent",
                RRF_RT_REG_DWORD,nullptr,&mode,&size)!=ERROR_SUCCESS||mode!=0;
            search.readLists();
        }
        if(k>='A'&&k<='Z')search.type((char)(k-'A'+'a'));
        else if(k==VK_ESCAPE){clear();return S_OK;}
        else if(k==VK_BACK)search.back();
        else if(k==VK_F2){toggle(search.selected);return S_OK;}
        else if(k==VK_TAB)search.generate();
        else if(k==VK_UP)search.move(-1);
        else if(k==VK_DOWN)search.move(1);
        else if(k==VK_PRIOR||k==VK_LEFT||k==VK_OEM_MINUS)search.page(-1);
        else if(k==VK_NEXT||k==VK_RIGHT||k==VK_OEM_PLUS)search.page(1);
        else {
            int index=k>='1'&&k<='5'?search.first()+(int)k-'1':search.selected;
            commit(index);return S_OK;
        }
        if(!search.length)clear();else show();
        return S_OK;
    }
    static HWND panel(){return FindWindowW(nullptr,testingLists()?L"KaoPocket.TestPanel":L"颜文字口袋 · KaoPocket");}
    void notifyPanel(){
        HWND h=panel();
        if(h)PostMessageW(h,0x8004,0,0);
    }
    void toggle(int i){
        if(i<0||i>=search.count||search.view==Search::Maker)return;
        bool ok=PersonalList::write(L"stars",search.at(i).text,true);
        if(ok){
            search.readLists();
            if(search.view==Search::Stars){
                search.personal(Search::Stars);
                search.selected=search.count?minIndex(i,search.count-1):0;
            }
            notifyPanel();
        }
        listError=!ok;
        show();
    }
    static int minIndex(int a,int b){return a<b?a:b;}
    void openMaker(){
        // An explicit candidate command opens the same panel. Never use a
        // user-configured command or an application search path in a TSF host.
        HWND h=panel();
        if(h){
            DWORD pid=0;GetWindowThreadProcessId(h,&pid);
            if(pid)AllowSetForegroundWindow(pid);
            if(PostMessageW(h,0x8003,0,0)){clear();return;}
        }else if(!testingLists()){
            wchar_t path[MAX_PATH]={};
            DWORD n=GetModuleFileNameW(instance,path,MAX_PATH);
            wchar_t* file=n&&n<MAX_PATH?wcsrchr(path,L'\\'):nullptr;
            if(file&&file-path+22<MAX_PATH&&!_wcsicmp(file+1,sizeof(void*)==8?L"KaoTip132-64.dll":L"KaoTip132-32.dll")){
                wcscpy(file+1,L"KaoPocket132.exe");
                wchar_t args[]=L"KaoPocket132.exe --generator";
                STARTUPINFOW si{};si.cb=sizeof(si);PROCESS_INFORMATION pi{};
                wchar_t folder[MAX_PATH];wcscpy(folder,path);folder[file-path]=0;
                if(CreateProcessW(path,args,nullptr,nullptr,FALSE,0,nullptr,folder,&si,&pi)){
                    AllowSetForegroundWindow(pi.dwProcessId);
                    CloseHandle(pi.hThread);CloseHandle(pi.hProcess);
                    clear();return;
                }
            }
        }
        panelError=true;show();
    }
    void commit(int index){
        if(!ctx||index<0||index>=search.count)return;
        if(search.view==Search::Maker){openMaker();return;}
        wchar_t chosen[514]={};int n=0;
        auto s=search.at(index).text;
        for(auto p=s;*p;p++){
            if(*p=='\n'&&(p==s||p[-1]!='\r'))chosen[n++]='\r';
            chosen[n++]=*p;
        }
        auto edit=new Edit(ctx,chosen);
        if(!edit)return;
        HRESULT hr=edit->run(id);edit->Release();
        if(SUCCEEDED(hr)){
            if(search.record&&PersonalList::write(L"recent",chosen,false))notifyPanel();
            clear();
        }else if(ctx){failed=true;show();}
    }
    int px(int v) const {return MulDiv(v,dpi,96);}
    void show() {
        if(!ctx)return;
        RECT r{};HWND parent=nullptr;bool valid=false;
        Edit* e=new Edit(ctx,nullptr);
        if(e){
            valid=SUCCEEDED(e->run(id))&&e->caret.bottom>e->caret.top;
            parent=e->owner;r=e->caret;e->Release();
        }
        if(!ctx)return;
        if(!parent)parent=GetFocus();
        if(!valid){
            POINT p{};
            if(!parent||!GetCaretPos(&p)||!ClientToScreen(parent,&p))GetCursorPos(&p);
            r={p.x,p.y,p.x,p.y+22};
        }
        dpi=parent?(int)GetDpiForWindow(parent):96;if(dpi<48)dpi=96;
        MONITORINFO mi{sizeof(mi)};GetMonitorInfoW(MonitorFromRect(&r,MONITOR_DEFAULTTONEAREST),&mi);
        int w=px(368),h=px(105+39*(search.count?pageSize:1));
        int left=r.left,top=r.bottom+px(4);
        if(left+w>mi.rcWork.right)left=mi.rcWork.right-w;
        if(left<mi.rcWork.left)left=mi.rcWork.left;
        if(top+h>mi.rcWork.bottom)top=r.top-h-px(4);
        if(top<mi.rcWork.top)top=mi.rcWork.top;
        bool created=!win;
        if(!win){
            WNDCLASSW wc{};wc.lpfnWndProc=Proc;wc.hInstance=instance;wc.lpszClassName=WindowName;
            wc.hCursor=LoadCursorW(nullptr,IDC_ARROW);
            if(!RegisterClassW(&wc)&&GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return;
            win=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW|WS_EX_TOPMOST,WindowName,Title,
                WS_POPUP,left,top,w,h,parent,nullptr,instance,this);
            if(!win){UnregisterClassW(WindowName,instance);return;}
        }
        SetWindowPos(win,HWND_TOPMOST,left,top,w,h,SWP_NOACTIVATE|SWP_SHOWWINDOW);
        InvalidateRect(win,nullptr,FALSE);
        NotifyWinEvent(created?EVENT_OBJECT_IME_SHOW:EVENT_OBJECT_IME_CHANGE,win,OBJID_WINDOW,CHILDID_SELF);
    }
    void paint(HWND hwnd) {
        PAINTSTRUCT ps{};HDC out=BeginPaint(hwnd,&ps);
        RECT full{};GetClientRect(hwnd,&full);
        HDC dc=CreateCompatibleDC(out);HBITMAP bm=CreateCompatibleBitmap(out,full.right,full.bottom);
        HGDIOBJ prior=SelectObject(dc,bm);SetBkMode(dc,TRANSPARENT);
        const COLORREF accent=RGB(72,78,215),dark=RGB(31,36,70),dim=RGB(97,107,142);
        auto fill=[&](RECT rect,COLORREF color){
            HBRUSH b=CreateSolidBrush(color);FillRect(dc,&rect,b);DeleteObject(b);
        };
        auto text=[&](const wchar_t* s,int x,int y,int width,int h,int point,COLORREF color,const wchar_t* family){
            RECT box={px(x),px(y),px(x+width),px(y+h)};
            HFONT font=CreateFontW(-px(point),0,0,0,FW_NORMAL,FALSE,FALSE,FALSE,DEFAULT_CHARSET,
                OUT_DEFAULT_PRECIS,CLIP_DEFAULT_PRECIS,CLEARTYPE_QUALITY,DEFAULT_PITCH,family);
            HGDIOBJ prev=SelectObject(dc,font);SetTextColor(dc,color);
            DrawTextW(dc,s,-1,&box,DT_NOPREFIX|DT_SINGLELINE|DT_VCENTER|DT_END_ELLIPSIS);
            SelectObject(dc,prev);DeleteObject(font);
        };
        fill(full,RGB(186,193,228));InflateRect(&full,-1,-1);fill(full,RGB(255,255,255));
        const wchar_t* ui=L"Microsoft YaHei UI";
        wchar_t digits[48]={};wchar_t word[33]={};
        if(search.view==Search::Stars)wcscpy(word,L"我的收藏");
        else if(search.view==Search::Recent)wcscpy(word,L"最近使用");
        else for(int i=0;i<search.length;i++)word[i]=search.code[i];
        text(word,14,0,168,40,18,accent,L"Segoe UI");
        text(search.flypy?L"小鹤":L"全拼",187,0,49,40,13,accent,ui);
        swprintf(digits,48,L"%d / %d",search.count?search.first()/pageSize+1:0,(search.count+pageSize-1)/pageSize);
        text(digits,245,0,78,40,13,dim,ui);text(L"‹    ›",320,0,47,40,20,accent,L"Segoe UI");
        if(!search.count)text(search.view==Search::Stars?L"还没有收藏。按 F2 收藏选中的颜文字":
            search.view==Search::Recent?L"还没有最近使用的颜文字":L"没有匹配项，试试 kaixin 或 ym",15,40,340,38,14,dim,ui);
        for(int row=0;row<pageSize && search.first()+row<search.count;row++){
            int idx=search.first()+row, y=40+39*row;
            auto item=search.at(idx);
            if(idx==search.selected)fill({px(6),px(y),px(362),px(y+38)},RGB(236,238,255));
            digits[0]=L'1'+row;digits[1]=0;
            text(digits,16,y,23,38,15,accent,ui);
            wchar_t flat[112]={};int pos=0;bool emoji=false;
            for(auto c=item.text;*c && pos<110;c++){
                if(*c==L'\r')continue;
                if(*c>=0xd800&&*c<=0xdbff)emoji=true;
                flat[pos++]=*c==L'\n'?L'↵':*c;
            }
            text(flat,42,y,224,38,pos>17?14:18,dark,emoji?L"Segoe UI Emoji":L"Segoe UI");
            text(item.label,269,y,61,38,13,dim,ui);
            if(search.view!=Search::Maker){
                bool star=search.stars.contains(item.text);
                text(star?L"♥":L"♡",334,y,25,38,18,star?RGB(220,70,129):dim,L"Segoe UI Symbol");
            }
        }
        int bottom=40+39*(search.count?pageSize:1);
        fill({px(6),px(bottom),px(362),px(bottom+32)},RGB(246,247,255));
        text(L"颜文字口袋 1.3.2",14,bottom,118,32,13,dim,ui);
        text(L"收藏",146,bottom,54,32,14,search.view==Search::Stars?dark:accent,ui);
        text(L"最近",218,bottom,54,32,14,search.view==Search::Recent?dark:accent,ui);
        text(L"生成器",289,bottom,68,32,14,accent,ui);
        const wchar_t* hint=panelError?L"请从托盘打开面板，或在面板中更新输入法":
            listError?L"暂时无法更新收藏，请稍后重试":
            failed?L"当前输入框未接受文字，Esc 取消":
            search.view==Search::Maker?L"空格打开生成器    Esc 取消":
            search.generated?(search.count==10?L"随机 10 个    1–5 选词    Tab 换一批    F2 收藏":L"随机候选    1–5 选词    Tab 换一批    F2 收藏"):
            L"1–5 选词    ← → 翻页    F2 收藏 / 取消    Esc 关闭";
        text(hint,13,bottom+32,348,31,12,failed||panelError||listError?RGB(187,58,74):dim,ui);
        BitBlt(out,0,0,full.right+1,full.bottom+1,dc,0,0,SRCCOPY);
        SelectObject(dc,prior);DeleteObject(bm);DeleteDC(dc);EndPaint(hwnd,&ps);
    }
    static LRESULT CALLBACK Proc(HWND hwnd,UINT msg,WPARAM wp,LPARAM lp) {
        auto self=(Service*)GetWindowLongPtrW(hwnd,GWLP_USERDATA);
        if(msg==WM_NCCREATE) {
            self=(Service*)((CREATESTRUCTW*)lp)->lpCreateParams;
            SetWindowLongPtrW(hwnd,GWLP_USERDATA,(LONG_PTR)self);
        }
        if(self)switch(msg){
        case WM_MOUSEACTIVATE:return MA_NOACTIVATE;
        case WM_PAINT:self->paint(hwnd);return 0;
        case WM_ERASEBKGND:return 1;
        case WM_MOUSEWHEEL:
            self->search.page(GET_WHEEL_DELTA_WPARAM(wp)>0?-1:1);InvalidateRect(hwnd,nullptr,FALSE);return 0;
        case WM_LBUTTONUP:{
            int x=MulDiv(LOWORD(lp),96,self->dpi),y=MulDiv(HIWORD(lp),96,self->dpi);
            self->AddRef();
            int bottom=40+39*(self->search.count?pageSize:1);
            if(y>=bottom&&y<bottom+32){
                if(x>=278)self->openMaker();
                else if(x>=124){
                    self->search.readLists();
                    self->search.personal(x<200?Search::Stars:Search::Recent);
                    self->failed=self->panelError=self->listError=false;
                    self->show();
                }
            }else if(y>=40&&y<bottom){
                int index=self->search.first()+(y-40)/39;
                if(x>=325&&self->search.view!=Search::Maker)self->toggle(index);
                else self->commit(index);
            }
            else if(y<40&&x>=310){self->search.page(x<337?-1:1);InvalidateRect(hwnd,nullptr,FALSE);}
            self->Release();return 0;
        }
        case WM_NCDESTROY:
            if(self->win==hwnd)self->win=nullptr;
            SetWindowLongPtrW(hwnd,GWLP_USERDATA,0);break;
        }
        return DefWindowProcW(hwnd,msg,wp,lp);
    }
};

struct Factory final:IClassFactory,Lifetime {
    REFCOUNT
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid,void** out) override{
        if(!out)return E_POINTER;
        *out=nullptr;
        if(iid!=IID_IUnknown&&iid!=IID_IClassFactory)return E_NOINTERFACE;
        *out=static_cast<IClassFactory*>(this);AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID iid,void** out) override {
        if(!out)return E_POINTER;
        *out=nullptr;
        if(outer)return CLASS_E_NOAGGREGATION;
        auto svc=new Service;
        if(!svc)return E_OUTOFMEMORY;
        HRESULT hr=svc->QueryInterface(iid,out);svc->Release();return hr;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL yes) override{
        if(yes)InterlockedIncrement(&objects);else InterlockedDecrement(&objects);return S_OK;
    }
};

BOOL WINAPI DllMain(HINSTANCE mod,DWORD reason,LPVOID){
    if(reason==DLL_PROCESS_ATTACH)instance=mod;
    return TRUE;
}
STDAPI DllGetClassObject(REFCLSID clsid,REFIID iid,void** out){
    if(!out)return E_POINTER;
    *out=nullptr;
    if(clsid!=ClassId)return CLASS_E_CLASSNOTAVAILABLE;
    auto factory=new Factory;
    if(!factory)return E_OUTOFMEMORY;
    HRESULT hr=factory->QueryInterface(iid,out);factory->Release();return hr;
}
STDAPI DllCanUnloadNow(){return objects?S_FALSE:S_OK;}
// Install the in-process class in this architecture's COM view. TSF profiles
// are shared, so only the 64-bit registration handles profile changes.
static HRESULT registerClass(const wchar_t* path) {
    HKEY root=nullptr,sub=nullptr;
    LSTATUS err=RegCreateKeyExW(HKEY_LOCAL_MACHINE,ClassPath,0,nullptr,0,KEY_WRITE,nullptr,&root,nullptr);
    if(err==0)err=RegSetValueExW(root,nullptr,0,REG_SZ,(BYTE*)Title,sizeof(Title));
    if(err==0)err=RegCreateKeyExW(root,L"InprocServer32",0,nullptr,0,KEY_WRITE,nullptr,&sub,nullptr);
    if(err==0)err=RegSetValueExW(sub,nullptr,0,REG_SZ,(const BYTE*)path,(DWORD)(2*wcslen(path)+2));
    if(err==0)err=RegSetValueExW(sub,L"ThreadingModel",0,REG_SZ,(const BYTE*)L"Apartment",sizeof(L"Apartment"));
    if(sub)RegCloseKey(sub); if(root)RegCloseKey(root);
    return HRESULT_FROM_WIN32(err);
}
static HRESULT profile(bool install,const wchar_t* path){
#ifdef _WIN64
    ITfInputProcessorProfileMgr* pm=nullptr;
    ITfCategoryMgr* cm=nullptr;
    HRESULT hr=CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&pm));
    if(FAILED(hr))return hr;
    hr=CoCreateInstance(CLSID_TF_CategoryMgr,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&cm));
    if(SUCCEEDED(hr)){
        const GUID cats[]={GUID_TFCAT_TIP_KEYBOARD,Immersive,TrayCap};
        if(install){
            hr=pm->RegisterProfile(ClassId,0x0804,Profile,Title,(ULONG)wcslen(Title),path,
                 (ULONG)wcslen(path),0,nullptr,0,FALSE,0);
            if(SUCCEEDED(hr))for(auto& cat:cats){
                hr=cm->RegisterCategory(ClassId,cat,ClassId);
                if(FAILED(hr))break;
            }
        }else{
            for(auto& cat:cats)cm->UnregisterCategory(ClassId,cat,ClassId);
            TF_INPUTPROCESSORPROFILE p{};
            if(SUCCEEDED(pm->GetProfile(TF_PROFILETYPE_INPUTPROCESSOR,0x0804,ClassId,Profile,nullptr,&p)))
                hr=pm->UnregisterProfile(ClassId,0x0804,Profile,0);
        }
        cm->Release();
    }
    pm->Release();return hr;
#else
    return S_OK;
#endif
}
STDAPI DllUnregisterServer(){
    HRESULT start=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
    HRESULT hr=profile(false,nullptr);
    LONG err=RegDeleteTreeW(HKEY_LOCAL_MACHINE,ClassPath);
    if(SUCCEEDED(start))CoUninitialize();
    if(FAILED(hr))return hr;
    return err==ERROR_FILE_NOT_FOUND?S_OK:HRESULT_FROM_WIN32(err);
}
STDAPI DllRegisterServer(){
    wchar_t file[MAX_PATH];
    DWORD len=GetModuleFileNameW(instance,file,MAX_PATH);
    if(!len||len>=MAX_PATH)return E_FAIL;
    HRESULT start=CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
    HRESULT hr=registerClass(file);
    if(SUCCEEDED(hr))hr=profile(true,file);
    if(SUCCEEDED(start))CoUninitialize();
    return hr;
}
