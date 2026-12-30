// Exercise only the current test thread. Never send input to the desktop.
#include "KaoTip.cpp"
#include <richedit.h>
static void drain(){
    MSG m;
    for(int i=0;i<12;i++){
        while(PeekMessageW(&m,nullptr,0,0,PM_REMOVE)){TranslateMessage(&m);DispatchMessageW(&m);}
        Sleep(8);
    }
}
#define STEP(x) do{HRESULT status=(x);if(FAILED(status)){printf("FAIL at %d result=%08lx\n",__LINE__,status);return 1;}}while(0)
int main(){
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
    HRESULT activated=pm->ActivateProfile(TF_PROFILETYPE_INPUTPROCESSOR,0x804,ClassId,Profile,nullptr,0x10000004);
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
    if(foreground==ClassId && c && GetFocus()==edit){
        DWORD mode=0,sz=sizeof(mode);
        RegGetValueW(HKEY_CURRENT_USER,L"Software\\KaoPocket",L"Flypy",RRF_RT_REG_DWORD,nullptr,&mode,&sz);
        const char* input=mode==1?"WWQU WEIQU ":"WEIQU ";
        for(;*input;input++){
            unsigned k=*input;
            BYTE neutral[256]={};SetKeyboardState(neutral);
            BOOL eaten=FALSE;
            LPARAM lp=1|(MapVirtualKeyW(k,MAPVK_VK_TO_VSC)<<16);
            HRESULT hr=keys->TestKeyDown(k,lp,&eaten);
            printf("pretest=%d mods=%d\n",eaten,GetKeyState(VK_SHIFT)<0||GetKeyState(VK_MENU)<0||GetKeyState(VK_CONTROL)<0||(GetKeyState(VK_CAPITAL)&1));
            if(eaten)hr=keys->KeyDown(k,lp,&eaten);
            printf("Step %u hr=%08lx eaten=%d candidate=%d\n",k,hr,eaten,FindWindowW(WindowName,Title)!=nullptr);
            if(!eaten||FAILED(hr)){printf("Failed to consume test key result=%08lx\n",hr);break;}
            if(SUCCEEDED(keys->TestKeyUp(k,lp|0xc0000000,&eaten))&&eaten)keys->KeyUp(k,lp|0xc0000000,&eaten);
        }
        drain();
        wchar_t text[80]={};
        GetWindowTextW(edit,text,80);
        ok=!wcscmp(text,mode==1?L"(◞‸◟)(◞‸◟)":L"(◞‸◟)");
        printf("RichEdit inserted %d chars, exact weiqu match=%d\n",(int)wcslen(text),ok);
        if(!ok){
            auto direct=new Edit(c,L"(◞‸◟)");
            HRESULT session=0;
            HRESULT r=c->RequestEditSession(client,direct,TF_ES_SYNC|TF_ES_READWRITE,&session);
            direct->Release();
            TF_STATUS ts{};HRESULT st=c->GetStatus(&ts);
            printf("Client %lu Direct edit result %08lx session %08lx length %d status %08lx dynamic %u\n",client,r,session,GetWindowTextLengthW(edit),st,(unsigned)ts.dwDynamicFlags);
        }
    }
    if(c)c->Release();if(document)document->Release();
    if(SUCCEEDED(last)&&prev.dwProfileType)
        pm->ActivateProfile(prev.dwProfileType,prev.langid,prev.clsid,prev.guidProfile,prev.hkl,0x10000004);
    puts("Closing test editor");DestroyWindow(frame);
    keys->Release();pm->Release();tm->Deactivate();tm->Release();OleUninitialize();
    return ok?0:3;
}
