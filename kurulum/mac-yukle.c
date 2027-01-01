// mac-ekran parçasını yalnızca pencere açan Wine sürecine yükler. Wine'ın penceresiz yardımcı süreçleri
// ve programın açtığı Mac yardımcıları da yükler ama onlarda hiçbir şey yapmaz; arayüz kitaplıkları boşuna belleğe alınmaz.
#include <dispatch/dispatch.h>
#include <dlfcn.h>
#include <mach-o/dyld.h>
#include <stdio.h>
#include <string.h>

static void yukle(void *bos)
{
    Dl_info bilgi;
    char yol[2048];
    if (!dladdr((void *)yukle, &bilgi)) return;
    snprintf(yol, sizeof yol, "%.*s/mac-ekran.dylib", (int)(strrchr(bilgi.dli_fname, '/') - bilgi.dli_fname), bilgi.dli_fname);
    dlopen(yol, RTLD_NOW);
}

static void dosyaYuklendi(const struct mach_header *baslik, intptr_t kayma)
{
    Dl_info bilgi;
    if (dladdr(baslik, &bilgi) && bilgi.dli_fname && strstr(bilgi.dli_fname, "winemac.so")) dispatch_async_f(dispatch_get_main_queue(), NULL, yukle);
}

__attribute__((constructor)) static void basla(void) { _dyld_register_func_for_add_image(dosyaYuklendi); }
