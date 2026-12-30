// The installer offers two language profiles served by the same text service.
static const GUID SeparateProfile = {0x3162d0a0,0xf853,0x4bce,{0xa3,0xb3,0xfe,0x13,0xdc,0x56,0x78,0xda}};
struct TestProfile {
    LANGID language=0x0804;
    GUID guid=Profile;
    explicit TestProfile(ITfInputProcessorProfileMgr* mgr){
        TF_INPUTPROCESSORPROFILE separate{};
        if(SUCCEEDED(mgr->GetProfile(TF_PROFILETYPE_INPUTPROCESSOR,0x040f,ClassId,SeparateProfile,nullptr,&separate))
           && (separate.dwFlags&2)){
            language=0x040f;guid=SeparateProfile;
        }
        printf("Testing language %04x\n",language);
    }
};
