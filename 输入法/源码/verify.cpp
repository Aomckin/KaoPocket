// Test the actual DLL, without registering it or relaying events from a user's application.
#include "KaoTip.cpp"
#include "test_lists.h"
struct Box:ITfContext,ITfInsertAtSelection {
    HWND hwnd=nullptr;LONG count=1;
    ULONG STDMETHODCALLTYPE AddRef()override{return ++count;}
    ULONG STDMETHODCALLTYPE Release()override{return --count;}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** result)override{
        *result=nullptr;
        if(id==__uuidof(ITfInsertAtSelection))*result=static_cast<ITfInsertAtSelection*>(this);
        else if(id==IID_IUnknown||id==__uuidof(ITfContext))*result=static_cast<ITfContext*>(this);
        else return E_NOINTERFACE;
        AddRef();return S_OK;
    }
    HRESULT STDMETHODCALLTYPE RequestEditSession(TfClientId,ITfEditSession* e,DWORD,HRESULT* r)override{
        *r=e->DoEditSession(1);return S_OK;
    }
    HRESULT STDMETHODCALLTYPE InsertTextAtSelection(TfEditCookie,DWORD flags,const WCHAR* text,LONG len,ITfRange**)override{
        if(!text||len!=(LONG)wcslen(text)||flags!=0)return E_FAIL;
        SendMessageW(hwnd,EM_REPLACESEL,TRUE,(LPARAM)text);return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetStatus(TF_STATUS* s)override{*s={};return S_OK;}
    HRESULT STDMETHODCALLTYPE GetActiveView(ITfContextView** view)override{*view=nullptr;return E_FAIL;}
    HRESULT STDMETHODCALLTYPE InsertEmbeddedAtSelection(TfEditCookie,DWORD,IDataObject*,ITfRange**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE InWriteSession(TfClientId,BOOL*)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetSelection(TfEditCookie,ULONG,ULONG,TF_SELECTION*,ULONG*)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE SetSelection(TfEditCookie,ULONG,const TF_SELECTION*)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetStart(TfEditCookie,ITfRange**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetEnd(TfEditCookie,ITfRange**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE EnumViews(IEnumTfContextViews**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetProperty(REFGUID,ITfProperty**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetAppProperty(REFGUID,ITfReadOnlyProperty**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE TrackProperties(const GUID**,ULONG,const GUID**,ULONG,ITfReadOnlyProperty**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE EnumProperties(IEnumTfProperties**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetDocumentMgr(ITfDocumentMgr**)override{return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE CreateRangeBackup(TfEditCookie,ITfRange*,ITfRangeBackup**)override{return E_NOTIMPL;}
};
#define CHECK(x) if(!(x)){printf("FAIL line %d %s\n",__LINE__,#x);return 1;}
int main(int argc,char** argv){
    if(argc==2&&!strcmp(argv[1],"--bridge")){
        CHECK(testingLists());
        PersonalList stars,recent;
        CHECK(stars.read(L"stars")&&stars.count==1&&stars.contains(L"(◞‸◟)\\\n♡"));
        CHECK(recent.read(L"recent")&&recent.count==0);
        CHECK(PersonalList::write(L"recent",stars.item[0],false));
        CHECK(PersonalList::write(L"stars",L"(*ˊᵕˋ)(˘ω˘)♡",true));
        return 0;
    }
    TestLists isolated;CHECK(isolated.isolated);
    for(int i=0;i<(int)_countof(entries);i++)CHECK(Search::faceId(entries[i].text)==i);
    HMODULE lib=LoadLibraryW(sizeof(void*)==8?L"KaoTip64.dll":L"KaoTip32.dll");
    CHECK(lib);
    const int iconSizes[]={16,20,24,32,48,64};
    for(int side : iconSizes){
        auto icon=(HICON)LoadImageW(lib,MAKEINTRESOURCEW(1),IMAGE_ICON,side,side,0);
        CHECK(icon);DestroyIcon(icon);
    }
    auto factoryFn=(decltype(&DllGetClassObject))GetProcAddress(lib,"DllGetClassObject");
    auto unload=(decltype(&DllCanUnloadNow))GetProcAddress(lib,"DllCanUnloadNow");
    CHECK(factoryFn&&unload&&GetProcAddress(lib,"DllRegisterServer")&&GetProcAddress(lib,"DllUnregisterServer"));
    IClassFactory* factory=nullptr;
    CHECK(SUCCEEDED(factoryFn(ClassId,IID_PPV_ARGS(&factory))));
    ITfKeyEventSink* key=nullptr;
    CHECK(SUCCEEDED(factory->CreateInstance(nullptr,IID_PPV_ARGS(&key))));
    factory->Release();
    Search q;
    for(auto row:table){
        q.reset();q.flypy=row.code[0]=='@';
        for(auto p=row.code+(q.flypy?1:0);*p;p++)q.type(*p);
        CHECK(!q.generated&&q.count>=(int)row.count);
        for(int i=0;i<q.count;i++)CHECK(q.list[i]<_countof(entries));
    }
    for(bool f=0;;f=true){
        q.reset();q.flypy=f;for(auto p="wwqu";*p;++p)q.type(*p);
        CHECK(f ? (q.count&&!wcscmp(q.at(0).text,L"(◞‸◟)")) : q.count==0);
        auto type=[&](const char* s){q.reset();while(*s)q.type(*s++);};
        type("sj");CHECK(!q.generated);
        type("svji");CHECK(q.generated==f);
        type("suiji");CHECK(q.generated&&q.count==10);
        q.back();CHECK(!q.generated);
        q.state=123456;
        q.type('i');
        unsigned long long reached=0;
        for(int n=0;n<1500;n++){
            CHECK(q.generated&&q.count==10&&q.selected==0);
            wchar_t saved[10][64];
            for(int i=0;i<10;i++){
                const auto& item=q.at(i);
                CHECK(wcslen(item.text)>4&&wcslen(item.text)<64);
                for(int j=0;j<i;j++)CHECK(wcscmp(saved[j],item.text)&&wcscmp(q.at(j).label,item.label));
                wcscpy(saved[i],item.text);
                for(unsigned a=0;a<_countof(actions);a++)
                    if(item.label==actions[a].label)reached|=1ULL<<a;
            }
            q.page(1);CHECK(q.first()==5);q.page(-1);CHECK(q.first()==0);
            for(int i=0;i<10;i++)CHECK(!wcscmp(saved[i],q.at(i).text));
            q.generate();
            for(int i=0;i<10;i++)for(int j=0;j<10;j++)CHECK(wcscmp(saved[i],q.at(j).text));
            bool changed=false;
            for(int i=0;i<10;i++)changed|=wcscmp(saved[i],q.at(i).text)!=0;
            CHECK(changed);
        }
        for(unsigned a=0;a<_countof(actions);a++)CHECK(reached&(1ULL<<a));
        type(f?"svjiwjan":"suijiwanan");CHECK(q.generated&&q.theme>>32&&q.count==10);
        type("suijixuexi");CHECK(q.generated&&q.theme>>32&&q.count==10);
        type("suijifeiben");CHECK(q.generated&&q.theme>>32&&q.count==10);
        for(int i=0;i<10;i++)CHECK(!wcscmp(q.at(i).label,L"飞奔"));
        type(f?"svjibcbc":"suijibaobao");CHECK(q.generated&&q.theme&&q.count==10);
        type(f?"svjikdxb":"suijikaixin");CHECK(q.generated&&q.theme&&q.count==10);
        type(f?"svjimcmc":"suijimaomao");CHECK(q.generated&&q.theme&&q.count==10);
        type("suijitutu");CHECK(q.generated&&q.poolCount>=10&&q.count==10);
        type("suijizzzzzz");CHECK(!q.generated&&!q.count);
        type("kaixin");auto item=q.at(3).text;
        CHECK(PersonalList::write(L"recent",item,false));q.readLists();
        type("kaixin");CHECK(item==q.at(0).text);
        q.learn=false;type("kaixin");CHECK(item!=q.at(0).text);q.learn=true;
        CHECK(PersonalList::write(L"stars",L"(*‘ω‘ *)人(⌒▽⌒)\r\n\\test",true));
        q.readLists();type(f?"uzch":"shoucang");CHECK(q.count==1&&!wcscmp(q.at(0).text,L"(*‘ω‘ *)人(⌒▽⌒)\n\\test"));
        type(f?"zvjb":"zuijin");CHECK(q.count==1&&!wcscmp(q.at(0).text,item));
        type(f?"ugigqi":"shengchengqi");CHECK(q.view==Search::Maker);
        isolated.reset();q.readLists();
        if(f)break;
    }
    for(const auto& t:themes){
        q.reset();q.flypy=t.code[0]=='@';
        for(auto p=q.flypy?"svji":"suiji";*p;p++)q.type(*p);
        for(auto p=t.code+(q.flypy?1:0);*p;p++)q.type(*p);
        CHECK(q.generated&&q.theme==t.mask&&q.count==10);
        for(int i=0;i<10;i++)for(int j=0;j<i;j++)CHECK(wcscmp(q.at(i).text,q.at(j).text));
    }
    LARGE_INTEGER begin,finish,freq;
    QueryPerformanceFrequency(&freq);QueryPerformanceCounter(&begin);
    unsigned checksum=0;
    for(int i=0;i<1000;i++){
        q.reset();q.flypy=true;
        for(auto p="svjikdxb";*p;p++){q.type(*p);checksum+=q.count;}
    }
    QueryPerformanceCounter(&finish);
    printf("8000 key updates: %.1f ms (%u)\n",1000.0*(finish.QuadPart-begin.QuadPart)/freq.QuadPart,checksum);
    Box c;
    c.hwnd=CreateWindowW(L"EDIT",L"",WS_POPUP|ES_MULTILINE,0,0,240,60,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    CHECK(c.hwnd);
    auto press=[&](WPARAM ch){
        // Keep this thread's synthetic test queue independent of physical modifiers.
        BYTE neutral[256]={};
        SetKeyboardState(neutral);
        BOOL b=FALSE;
        key->OnTestKeyDown(&c,ch,0,&b);if(!b)return false;
        key->OnKeyDown(&c,ch,0,&b);
        key->OnKeyUp(&c,ch,0,&b);
        return b!=0;
    };
    auto query=[&](const char* s){while(*s)if(!press(*s++))return false;return true;};
    auto equals=[&](const wchar_t* str){
        wchar_t text[256]={};GetWindowTextW(c.hwnd,text,256);return wcscmp(text,str)==0;
    };
    CHECK(!press(VK_SPACE));
    CHECK(query("WEIQU"));CHECK(press(VK_SPACE));CHECK(equals(L"(◞‸◟)"));
    CHECK(query("YM"));CHECK(press(VK_NEXT));CHECK(press('1'));
    CHECK(equals(L"(◞‸◟)(ಥ﹏ಥ)"));
    CHECK(query("KX"));CHECK(press(VK_ESCAPE));CHECK(equals(L"(◞‸◟)(ಥ﹏ಥ)"));
    SetWindowTextW(c.hwnd,L"");CHECK(query("BAOBAOX"));CHECK(press(VK_BACK));CHECK(press('1'));
    CHECK(equals(L"(づ｡◕‿‿◕｡)づ"));
    SetWindowTextW(c.hwnd,L"");CHECK(query("SUIJI"));CHECK(press(VK_TAB));
    CHECK(press(VK_NEXT));CHECK(press('5'));CHECK(GetWindowTextLengthW(c.hwnd)>4);
    CHECK(!press(VK_TAB));CHECK(query("SUIJI"));CHECK(press(VK_BACK));CHECK(!press(VK_TAB));
    CHECK(press(VK_ESCAPE));
    isolated.reset();
    CHECK(query("WEIQU"));CHECK(press(VK_F2));CHECK(press(VK_ESCAPE));
    SetWindowTextW(c.hwnd,L"");
    CHECK(query("SHOUCANG"));CHECK(press(VK_SPACE));CHECK(equals(L"(◞‸◟)"));
    CHECK(query("ZUIJIN"));CHECK(press(VK_SPACE));CHECK(equals(L"(◞‸◟)(◞‸◟)"));
    CHECK(query("SHOUCANG"));CHECK(press(VK_F2));CHECK(!press(VK_F2));CHECK(press(VK_ESCAPE));
    HWND fixture=CreateWindowW(L"STATIC",L"KaoPocket.TestPanel",WS_POPUP,0,0,10,10,nullptr,nullptr,nullptr,nullptr);
    CHECK(fixture);CHECK(query("SHENGCHENGQI"));CHECK(press(VK_SPACE));
    MSG notice{};CHECK(PeekMessageW(&notice,fixture,0x8003,0x8003,PM_REMOVE));DestroyWindow(fixture);
    CHECK(query("WQ"));key->OnSetFocus(FALSE);CHECK(!press(VK_RETURN));
    CHECK(c.count==1);key->Release();DestroyWindow(c.hwnd);CHECK(unload()==S_OK);FreeLibrary(lib);
    printf("PASS %u-bit: %u codes, DLL exports, TSF fixture, edit text, paging, escape, backspace, focus and release\n",
           (unsigned)sizeof(void*)*8,(unsigned)_countof(table));return 0;
}
