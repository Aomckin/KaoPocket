// Exercise only the current test thread. Never send input to the desktop.
#include "KaoTip.cpp"
#include "test_lists.h"
#include "test_profile.h"
#include <richedit.h>
static void drain(){
    MSG m;
    for(int i=0;i<12;i++){
        while(PeekMessageW(&m,nullptr,0,0,PM_REMOVE)){TranslateMessage(&m);DispatchMessageW(&m);}
        Sleep(8);
    }
}
#define STEP(x) do{HRESULT status=(x);if(FAILED(status)){printf("FAIL at %d result=%08lx\n",__LINE__,status);return 1;}}while(0)
int main(int argc,char** argv){
    TestLists isolated;if(!isolated.isolated)return 4;
    bool directSink=argc==2&&!strcmp(argv[1],"--direct-sink");
    setbuf(stdout,nullptr);
    puts("Starting test editor");
    STEP(OleInitialize(nullptr));
    ITfThreadMgr* tm=nullptr;
    STEP(CoCreateInstance(CLSID_TF_ThreadMgr,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&tm)));
    TfClientId client;
    STEP(tm->Activate(&client));
    ITfInputProcessorProfileMgr* pm=nullptr;
    STEP(CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&pm)));
    HMODULE editor=LoadLibraryW(L"msftedit.dll");
    HWND frame=CreateWindowW(L"STATIC",L"KaoPocket local input test",WS_POPUP,-10000,-10000,440,190,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
    HWND edit=CreateWindowW(L"RICHEDIT50W",nullptr,WS_CHILD|WS_VISIBLE|ES_MULTILINE,0,0,430,180,frame,nullptr,GetModuleHandleW(nullptr),nullptr);
    if(!edit||!editor)return 2;
    SendMessageW(edit,EM_SETEDITSTYLE,SES_USECTF,SES_USECTF);
    ShowWindow(frame,SW_SHOW);SetFocus(edit);drain();
    TF_INPUTPROCESSORPROFILE prev{};
    HRESULT last=pm->GetActiveProfile(GUID_TFCAT_TIP_KEYBOARD,&prev);
    // Only the test process. Do not change session or system defaults.
    puts("Activating test profile");
    TestProfile target(pm);
    HRESULT activated=pm->ActivateProfile(TF_PROFILETYPE_INPUTPROCESSOR,target.language,ClassId,target.guid,nullptr,0x10000004);
    printf("Activation result %08lx\n",activated);
    drain();
    TF_INPUTPROCESSORPROFILE now{};
    HRESULT active=pm->GetActiveProfile(GUID_TFCAT_TIP_KEYBOARD,&now);
    ITfKeystrokeMgr* keys=nullptr;STEP(tm->QueryInterface(IID_PPV_ARGS(&keys)));
    CLSID foreground{};
    keys->GetForeground(&foreground);
    ITfDocumentMgr* document=nullptr;tm->GetFocus(&document);
    ITfContext* c=nullptr;
    if(document)document->GetTop(&c);
    printf("ActivateProfile=%08lx, current=%d, active key sink=%d, edit context=%d, focus=%d\n",
        activated,SUCCEEDED(active)&&now.clsid==ClassId,foreground==ClassId,c!=nullptr,GetFocus()==edit);
    bool ok=false;
    if(SUCCEEDED(activated) && SUCCEEDED(active) && now.langid==target.language &&
       now.guidProfile==target.guid && foreground==ClassId && c && GetFocus()==edit){
        DWORD mode=0,sz=sizeof(mode);
        RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Flypy",RRF_RT_REG_DWORD,nullptr,&mode,&sz);
        const char* input=mode==1?"WWQU WEIQU ":"WEIQU ";
        // An isolated desktop may have a TSF context but no foreground key dispatch.
        // Only bypass the foreground dispatcher when explicitly requested.
        ITfKeyEventSink* sink=nullptr;
        if(directSink){
            puts("Direct input service test, no foreground keyboard dispatch");
            STEP(CoCreateInstance(ClassId,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&sink)));
        }
        auto press=[&](unsigned k){
            BYTE neutral[256]={};SetKeyboardState(neutral);
            BOOL eaten=FALSE;
            LPARAM lp=1|(MapVirtualKeyW(k,MAPVK_VK_TO_VSC)<<16);
            HRESULT hr=sink?sink->OnTestKeyDown(c,k,lp,&eaten):keys->TestKeyDown(k,lp,&eaten);
            printf("pretest=%d mods=%d\n",eaten,GetKeyState(VK_SHIFT)<0||GetKeyState(VK_MENU)<0||GetKeyState(VK_CONTROL)<0||(GetKeyState(VK_CAPITAL)&1));
            if(eaten)hr=sink?sink->OnKeyDown(c,k,lp,&eaten):keys->KeyDown(k,lp,&eaten);
            printf("Step %u hr=%08lx eaten=%d candidate=%d\n",k,hr,eaten,FindWindowW(WindowName,Title)!=nullptr);
            if(!eaten||FAILED(hr)){printf("Failed to consume test key result=%08lx\n",hr);return false;}
            lp|=0xc0000000;
            if(sink){
                if(SUCCEEDED(sink->OnTestKeyUp(c,k,lp,&eaten))&&eaten)sink->OnKeyUp(c,k,lp,&eaten);
            }else if(SUCCEEDED(keys->TestKeyUp(k,lp,&eaten))&&eaten)keys->KeyUp(k,lp,&eaten);
            return true;
        };
        auto type=[&](const char* s){while(*s)if(!press(*s++))return false;return true;};
        bool typed=type(input);
        drain();
        wchar_t text[80]={};
        GetWindowTextW(edit,text,80);
        ok=typed&&!wcscmp(text,mode==1?L"(◞‸◟)(◞‸◟)":L"(◞‸◟)");
        printf("RichEdit inserted %d chars, exact weiqu match=%d\n",(int)wcslen(text),ok);
        if(!ok){
            auto direct=new Edit(c,L"(◞‸◟)");
            HRESULT session=0;
            HRESULT r=c->RequestEditSession(client,direct,TF_ES_SYNC|TF_ES_READWRITE,&session);
            direct->Release();
            TF_STATUS ts{};HRESULT st=c->GetStatus(&ts);
            printf("Client %lu Direct edit result %08lx session %08lx length %d status %08lx dynamic %u\n",client,r,session,GetWindowTextLengthW(edit),st,(unsigned)ts.dwDynamicFlags);
        }
        auto randomChoice=[&](const char* code,bool lastChoice){
            SetWindowTextW(edit,L"");
            if(!type(code))return false;
            HWND candidate=FindWindowExW(nullptr,nullptr,WindowName,Title);
            while(candidate&&GetWindowThreadProcessId(candidate,nullptr)!=GetCurrentThreadId())
                candidate=FindWindowExW(nullptr,candidate,WindowName,Title);
            if(!candidate||!IsWindowVisible(candidate))return false;
            if(!(lastChoice?(press(VK_TAB)&&press(VK_NEXT)&&press('5')):press(VK_SPACE)))return false;
            GetWindowTextW(edit,text,80);
            Search query;query.flypy=mode==1;
            for(auto p=code;*p;p++)query.type(*p-'A'+'a');
            if(!query.generated||query.count!=10)return false;
            for(auto& a:actions){
                if(query.theme&&!(query.theme&(1ULL<<(&a-actions))))continue;
                for(unsigned i=0;i<a.expressionCount;i++)for(unsigned j=0;j<a.cheekCount;j++){
                    wchar_t value[64];
                    swprintf(value,64,L"%ls%ls%ls%ls%ls",a.left,a.cheeks[j].left,a.expressions[i],a.cheeks[j].right,a.right);
                    if(!wcscmp(text,value))return true;
                }
            }
            return false;
        };
        ok=ok&&randomChoice("SUIJI",true)&&randomChoice("SUIJIKAIXIN",true)&&randomChoice("SUIJIXUEXI",true)
            &&(mode!=1||(randomChoice("SVJI",false)&&randomChoice("SVJIMCMC",true)));
        if(ok){
            SetWindowTextW(edit,L"");
            ok=type("TUTU ")&&GetWindowTextW(edit,text,80)>0;
            Search rabbit;rabbit.flypy=mode==1;
            for(auto p="tutu";*p;++p)rabbit.type(*p);
            ok=ok&&rabbit.count>50&&!wcscmp(text,rabbit.at(0).text);
        }
        if(ok){
            SetWindowTextW(edit,L"");
            isolated.reset();
            ok=type("WEIQU")&&press(VK_F2)&&press(VK_ESCAPE)&&type("SHOUCANG ")&&type("ZUIJIN ");
            ok=ok&&GetWindowTextW(edit,text,80)>0&&!wcscmp(text,L"(◞‸◟)(◞‸◟)");
            printf("Shared favorites and recent passed=%d\n",ok);
        }
        if(sink){sink->OnSetFocus(FALSE);sink->Release();}
        printf("Random candidates: suiji + Tab + PgDn + 5, flypy=%lu, passed=%d\n",mode,ok);
    }
    if(c)c->Release();if(document)document->Release();
    if(SUCCEEDED(last)&&prev.dwProfileType)
        pm->ActivateProfile(prev.dwProfileType,prev.langid,prev.clsid,prev.guidProfile,prev.hkl,0x10000004);
    puts("Closing test editor");DestroyWindow(frame);
    keys->Release();pm->Release();tm->Deactivate();tm->Release();OleUninitialize();
    return ok?0:3;
}
