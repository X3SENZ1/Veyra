#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
#include <unistd.h>
#include <libgen.h>
#include <string.h>
#include <stdlib.h>
#include <pthread.h>
#include <signal.h>
#include "general.h"

extern int zapret_main(int, char **);
static HANDLE events[2], ready;
void veyra_ready(void) {
    if (ready) SetEvent(ready);
}
static void *watch(void *unused) {
    WaitForMultipleObjects(2, events, FALSE, INFINITE);
    raise(SIGTERM);
    Sleep(2000);
    ExitProcess(0);
    return NULL;
}
int main(int argc, char **argv) {
    int check = argc>=2 && !strcmp(argv[1],"--check");
    if (check ? argc>3 : argc!=4) return 2;
    const char *id=argc==2 ? "0" : argv[argc-1];
    if (!*id || strlen(id)>3 || strspn(id,"0123456789")!=strlen(id)) return 2;
    unsigned index=atoi(id);
    if(index>=sizeof(profiles)/sizeof(profiles[0])) return 2;
    const char **profile=profiles[index];
    if (!check) {
        if (!*argv[1] || !*argv[2] ||
            strspn(argv[1],"0123456789")!=strlen(argv[1]) ||
            strspn(argv[2],"0123456789")!=strlen(argv[2])) return 2;
        char key[96];
        events[0]=OpenProcess(SYNCHRONIZE,FALSE,strtoul(argv[1],NULL,10));
        snprintf(key,sizeof(key),"Local\\Veyra-stop-%s",argv[2]);
        events[1]=OpenEventA(SYNCHRONIZE,FALSE,key);
        snprintf(key,sizeof(key),"Local\\Veyra-ready-%s",argv[2]);
        ready=OpenEventA(EVENT_MODIFY_STATE,FALSE,key);
        if (!events[0] || !events[1] || !ready) return 3;
        pthread_t thread;
        if(pthread_create(&thread,NULL,watch,NULL)) return 4;
    }
    char path[4096];
    ssize_t len=readlink("/proc/self/exe",path,sizeof(path)-1);
    if(len<=0 || len>=sizeof(path)-1) return 5;
    path[len]=0;
    if(chdir(dirname(path))) return 5;
    char *args[sizeof(profiles[0])/sizeof(*profile)+3];
    int n=0;
    args[n++]=argv[0];
    if(check) args[n++]=strdup("--dry-run");
    for(size_t i=0;profile[i];i++) args[n++]=strdup(profile[i]);
    args[n]=NULL;
    return zapret_main(n,args);
}
