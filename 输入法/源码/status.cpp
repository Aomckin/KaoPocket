#include "KaoTip.cpp"
#include "test_profile.h"
int main(){
    CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED);
    ITfInputProcessorProfileMgr* pm=nullptr;
    HRESULT hr=CoCreateInstance(CLSID_TF_InputProcessorProfiles,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&pm));
    if(FAILED(hr))return 20;
    TF_INPUTPROCESSORPROFILE profile{};
    TestProfile target(pm);
    const LANGID languages[]={0x0804,0x0411,0x0409,0x040f};
    for(auto lang:languages){
        IEnumTfInputProcessorProfiles* list=nullptr;
        if(FAILED(pm->EnumProfiles(lang,&list))||!list)continue;
        TF_INPUTPROCESSORPROFILE row{};ULONG n=0;
        while(list->Next(1,&row,&n)==S_OK && n){
            if((row.dwFlags&2) && (row.catid==GUID_TFCAT_TIP_KEYBOARD || row.dwProfileType==TF_PROFILETYPE_KEYBOARDLAYOUT))
                printf("Enabled %04x type=%lu class=%08lx hkl=%p %s\n",lang,row.dwProfileType,row.clsid.Data1,
                       row.hkl,row.clsid==ClassId?"KaoPocket":"");
        }
        list->Release();
    }
    hr=pm->GetProfile(TF_PROFILETYPE_INPUTPROCESSOR,target.language,ClassId,target.guid,nullptr,&profile);
    printf("TSF profile: %08lx flags=%08lx keyboard=%d\n",hr,profile.dwFlags,profile.catid==GUID_TFCAT_TIP_KEYBOARD);
    ITfInputProcessorProfiles* ip=nullptr;
    BOOL enabled=FALSE;
    if(SUCCEEDED(pm->QueryInterface(IID_PPV_ARGS(&ip)))){
        HRESULT result=ip->IsEnabledLanguageProfile(ClassId,target.language,target.guid,&enabled);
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
