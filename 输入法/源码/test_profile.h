// The installer offers two language profiles served by the same text service.
static const GUID SeparateProfile = {0xaae9dca0,0x1fad,0x4fa3,{0x81,0x42,0x5b,0x00,0x21,0x83,0x4c,0x09}};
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
