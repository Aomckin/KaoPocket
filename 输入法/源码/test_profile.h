// The installer offers two language profiles served by the same text service.
static const GUID SeparateProfile = {0xcb5ef84f,0x578a,0x4710,{0x9e,0x22,0x50,0xcb,0x97,0xc8,0x47,0x60}};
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
