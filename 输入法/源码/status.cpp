#include "KaoTip.cpp"
int main(){
    CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
    ITfInputProcessorProfileMgr* pm=nullptr;
    HRESULT hr=CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&pm));
    if(FAILED(hr))return 20;
    TF_INPUTPROCESSORPROFILE profile{};
    hr=pm->GetProfile(TF_PROFILETYPE_INPUTPROCESSOR,0x0804,ClassId,Profile,nullptr,&profile);
    printf("TSF profile: %08lx flags=%08lx keyboard=%d\n",hr,profile.dwFlags,profile.catid==GUID_TFCAT_TIP_KEYBOARD);
    ITfInputProcessorProfiles* ip=nullptr;
    BOOL enabled=FALSE;
    if(SUCCEEDED(pm->QueryInterface(IID_PPV_ARGS(&ip)))){
        HRESULT result=ip->IsEnabledLanguageProfile(ClassId,0x0804,Profile,&enabled);
        printf("Enabled check: %08lx, enabled=%d\n",result,enabled);ip->Release();
    }
    pm->Release();
    ITfTextInputProcessor* svc=nullptr;
    HRESULT com=CoCreateInstance(ClassId,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&svc));
    printf("COM activation: %08lx\n",com);
    if(svc)svc->Release();
    CoUninitialize();
    return SUCCEEDED(hr)&&enabled&&SUCCEEDED(com)&&profile.catid==GUID_TFCAT_TIP_KEYBOARD?0:1;
}
