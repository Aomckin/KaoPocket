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

static const CLSID ClassId={0xd79ffebd,0x9829,0x4f17,{0x98,0x7d,0x94,0x81,0x06,0xa0,0x71,0x61}};
static const GUID Profile={0xda238b16,0x13ed,0x44bc,{0x95,0xec,0x27,0xe7,0x27,0x48,0x6a,0x40}};
static const GUID Immersive={0x13a016df,0x560b,0x46cd,{0x94,0x7a,0x4c,0x3a,0xf1,0xe0,0xe3,0x5d}};
static const GUID TrayCap={0x25504fb4,0x7bab,0x4bc1,{0x9c,0x69,0xcf,0x81,0x89,0x0f,0x0e,0xf5}};
static const wchar_t Title[]=L"颜文字口袋";
static const wchar_t ClassPath[]=L"SOFTWARE\\Classes\\CLSID\\{D79FFEBD-9829-4F17-987D-948106A07161}";
static const wchar_t WindowName[]=L"KaoPocket.Candidates.d79ffebd";
static HINSTANCE instance;
static LONG objects;
constexpr int pageSize=5;
struct Entry { const wchar_t *text,*label; };
struct Lookup { const char* code; unsigned offset,count; };
struct Blush {const wchar_t *left,*right;};
struct Theme {const char* code;unsigned mask;};
struct Gesture {
    const wchar_t *label,*left,*right;
    const wchar_t* const* expressions;
    unsigned expressionCount;
    const Blush* cheeks;
    unsigned cheekCount;
};
#include "dict.inc"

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
    unsigned state=0,theme=0;
    int poolCount=0;
    unsigned short preferred[12]={};
    int preferenceCount=0;
    unsigned next(unsigned bound){
        if(!state){
            LARGE_INTEGER tick;
            QueryPerformanceCounter(&tick);
            state=(tick.LowPart^GetCurrentThreadId())|1u;
        }
        state^=state<<13;state^=state>>17;state^=state<<5;
        return state%bound;
    }
    void remember(int index){
        if(!learn||generated)return;
        auto item=list[index];
        int i=0;
        while(i<preferenceCount&&preferred[i]!=item)i++;
        if(i==preferenceCount&&preferenceCount<(int)_countof(preferred))preferenceCount++;
        if(i==preferenceCount)--i;
        for(;i>0;i--)preferred[i]=preferred[i-1];
        preferred[0]=item;
    }
    void promote(){
        if(!learn)return;
        for(int p=0;p<preferenceCount;p++)for(int i=0;i<count;i++)if(list[i]==preferred[p]){
            auto item=list[i];
            memmove(list+1,list,i*sizeof(*list));list[0]=item;return;
        }
    }
    bool repeated(const wchar_t* s,int n,int prior) const{
        for(int i=0;i<n;i++)if(!wcscmp(choices[i].text,s))return true;
        for(int i=0;i<prior;i++)if(!wcscmp(previous[i],s))return true;
        return false;
    }
    void generate(){
        static_assert(_countof(actions)>=batch&&_countof(actions)<=32,"Unexpected gesture count");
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
            for(unsigned i=0;i<_countof(actions);++i)if(!theme||(theme&(1u<<i)))pool[size++]=i;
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
        count=selected=poolCount=0;theme=0;generated=false;
        if(!length)return;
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
    void reset() {SecureZeroMemory(code,sizeof(code));length=count=selected=0;generated=false;}
    void type(char c) {if(length<32){code[length++]=c;code[length]=0;refresh();}}
    void back() {if(length){code[--length]=0;refresh();}}
    int first() const {return selected/pageSize*pageSize;}
    void move(int delta) { if(count)selected=(selected+count+delta)%count; }
    void page(int step) {
        int n=first()+pageSize*step;
        selected=n<0&&count?(count-1)/pageSize*pageSize:n>=count?0:n;
    }
    const Entry& at(int i) const {return generated?choices[i]:entries[list[i]];}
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
    bool advised=false,failed=false;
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
        down[k]=true;failed=false;
        if(!ctx){
            ctx=c;ctx->AddRef();
            DWORD mode=0,size=sizeof(mode);
            search.flypy=RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Flypy",
                RRF_RT_REG_DWORD,nullptr,&mode,&size)==ERROR_SUCCESS&&mode==1;
            size=sizeof(mode);
            search.learn=RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Learn",
                RRF_RT_REG_DWORD,nullptr,&mode,&size)!=ERROR_SUCCESS||mode!=0;
            if(!search.learn)search.preferenceCount=0;
        }
        if(k>='A'&&k<='Z')search.type((char)(k-'A'+'a'));
        else if(k==VK_ESCAPE){clear();return S_OK;}
        else if(k==VK_BACK)search.back();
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
    void commit(int index){
        if(!ctx||index<0||index>=search.count)return;
        auto edit=new Edit(ctx,search.at(index).text);
        if(!edit)return;
        HRESULT hr=edit->run(id);edit->Release();
        if(SUCCEEDED(hr)){search.remember(index);clear();}else if(ctx){failed=true;show();}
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
        int w=px(368),h=px(72+39*(search.count?pageSize:1));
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
        for(int i=0;i<search.length;i++)word[i]=search.code[i];
        text(word,14,0,168,40,18,accent,L"Segoe UI");
        text(search.flypy?L"小鹤":L"全拼",187,0,49,40,13,accent,ui);
        swprintf(digits,48,L"%d / %d",search.count?search.first()/pageSize+1:0,(search.count+pageSize-1)/pageSize);
        text(digits,245,0,78,40,13,dim,ui);text(L"‹    ›",320,0,47,40,20,accent,L"Segoe UI");
        if(!search.count)text(L"没有匹配项，试试 kaixin 或 ym",15,40,330,38,14,dim,ui);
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
            text(item.label,273,y,85,38,13,dim,ui);
        }
        int bottom=40+39*(search.count?pageSize:1);
        const wchar_t* hint=search.generated?(search.count==10?L"随机 10 个    1–5 选词    ← → 翻页    Tab 换一批":L"随机候选    1–5 选词    ← → 翻页    Tab 换一批"):
            L"颜文字口袋 1.2    1–5 选词    ← → 翻页    Esc 取消";
        text(failed?L"当前输入框未接受文字，Esc 取消":hint,13,bottom,348,31,12,failed?RGB(187,58,74):dim,ui);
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
            if(y>=40&&y<235)self->commit(self->search.first()+(y-40)/39);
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
