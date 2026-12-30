#pragma once
// Same registry representation as SharedLists.cs. No query text, window names
// or application identifiers are stored. Use an isolated key in test hosts.
static bool testingLists(){
    wchar_t flag[2]={};
    return GetEnvironmentVariableW(L"KAOPOCKET_TEST_LIBRARY",flag,2)==1&&flag[0]=='1';
}
static const wchar_t *personalKey(){
    static const wchar_t root[]=L"Software\\KaoPocket\\Library";
    static const wchar_t test[]=L"Software\\KaoPocket\\TestLibrary13";
    return testingLists()?test:root;
}
static void* allocateList(size_t bytes){return HeapAlloc(GetProcessHeap(),HEAP_ZERO_MEMORY,bytes);}
static void freeList(void* p){if(p)HeapFree(GetProcessHeap(),0,p);}
struct PersonalList {
    static constexpr DWORD maxBytes=16*1024*1024;
    wchar_t* data=nullptr;
    const wchar_t** item=nullptr;
    int count=0;
    PersonalList()=default;
    PersonalList(const PersonalList&)=delete;
    ~PersonalList(){clear();}
    void clear(){freeList(data);freeList(item);data=nullptr;item=nullptr;count=0;}
    bool read(const wchar_t* name){
        clear();
        DWORD size=0;
        auto result=RegGetValueW(HKEY_CURRENT_USER,personalKey(),name,RRF_RT_REG_MULTI_SZ,nullptr,nullptr,&size);
        if(result==ERROR_FILE_NOT_FOUND)return true;
        if(result!=ERROR_SUCCESS||size>maxBytes||size%2)return false;
        size+=4; // allow RegGetValue to complete the terminator of an empty .NET list
        data=(wchar_t*)allocateList(size+4);
        if(!data)return false;
        if(RegGetValueW(HKEY_CURRENT_USER,personalKey(),name,RRF_RT_REG_MULTI_SZ,nullptr,data,&size)!=ERROR_SUCCESS){
            clear();return false;
        }
        int total=0;
        for(auto p=data;*p;p+=wcslen(p)+1){
            if(wcslen(p)>256||++total>65536){clear();return false;}
        }
        if(!total)return true;
        item=(const wchar_t**)allocateList(total*sizeof(*item));
        if(!item){clear();return false;}
        for(auto p=data;*p;p+=wcslen(p)+1)item[count++]=p;
        return true;
    }
    static bool same(const wchar_t* plain,const wchar_t* value){
        while(*plain&&*value){
            if(*value=='\r'&&value[1]=='\n')value++;
            if(*plain++!=*value++)return false;
        }
        return !*plain&&!*value;
    }
    bool contains(const wchar_t* value) const{
        for(int i=0;i<count;++i)if(same(item[i],value))return true;
        return false;
    }
    static bool write(const wchar_t* name,const wchar_t* value,bool toggle){
        if(!value||!*value)return false;
        wchar_t normalized[257]={};int n=0;
        for(auto p=value;*p;p++){
            if(*p=='\r'&&p[1]=='\n')continue;
            if(n>=256)return false;
            normalized[n++]=*p;
        }
        HANDLE mutex=CreateMutexW(nullptr,FALSE,L"Local\\KaoPocket.Lists.13");
        if(!mutex)return false;
        DWORD lock=WaitForSingleObject(mutex,35);
        bool ok=false;
        if(lock==WAIT_OBJECT_0||lock==WAIT_ABANDONED){
            PersonalList old;
            if(old.read(name)){
                bool add=!toggle||!old.contains(normalized);
                size_t capacity=n+3;
                for(int i=0;i<old.count;i++)capacity+=wcslen(old.item[i])+1;
                auto out=capacity<=maxBytes/2?(wchar_t*)allocateList(capacity*2):nullptr;
                if(out){
                    size_t end=0;
                    if(add){wcscpy(out,normalized);end=n+1;}
                    for(int i=0,kept=0;i<old.count&&(toggle||kept<47);i++){
                        if(!wcscmp(old.item[i],normalized))continue;
                        wcscpy(out+end,old.item[i]);end+=wcslen(old.item[i])+1;kept++;
                    }
                    HKEY key=nullptr;
                    if(RegCreateKeyExW(HKEY_CURRENT_USER,personalKey(),0,nullptr,0,KEY_SET_VALUE,nullptr,&key,nullptr)==ERROR_SUCCESS){
                        ok=RegSetValueExW(key,name,0,REG_MULTI_SZ,(BYTE*)out,(DWORD)(end?end+1:2)*2)==ERROR_SUCCESS;
                        RegCloseKey(key);
                    }
                    freeList(out);
                }
            }
            ReleaseMutex(mutex);
        }
        CloseHandle(mutex);
        return ok;
    }
};
