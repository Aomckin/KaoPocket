// The installer offers two language profiles served by the same text service.
static const GUID SeparateProfile = {0x5d1dc477,0x6341,0x4001,{0x9c,0x45,0xc9,0xdc,0x3b,0xad,0x47,0x4a}};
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
