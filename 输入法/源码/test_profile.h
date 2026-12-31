// The installer offers two language profiles served by the same text service.
static const GUID SeparateProfile = {0xd09d0c21,0x5ebf,0x4054,{0xaf,0x0a,0xa1,0xf6,0x6f,0x94,0x64,0x13}};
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
