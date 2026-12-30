// Only in the test programs. The installed service sees this process-local
// flag and uses a dedicated registry key instead of a user's data.
struct TestLists {
    bool isolated=false;
    TestLists(){
        isolated=SetEnvironmentVariableW(L"KAOPOCKET_TEST_LIBRARY",L"1")&&
            !wcscmp(personalKey(),L"Software\\KaoPocket\\TestLibrary13");
        if(isolated)reset();
    }
    void reset(){
        if(!isolated)return;
        RegDeleteKeyValueW(HKEY_CURRENT_USER,personalKey(),L"stars");
        RegDeleteKeyValueW(HKEY_CURRENT_USER,personalKey(),L"recent");
    }
    ~TestLists(){
        if(isolated){
            reset();
            RegDeleteKeyW(HKEY_CURRENT_USER,personalKey());
        }
    }
};
