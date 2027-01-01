// Mac'te pencere görüntüsünü hızlandırır. Wine pencereyi sRGB renklerle çizer; pencerenin renk uzayı ekranınki olunca macOS
// her karede bütün noktaları işlemciyle dönüştürür ve Retina ekranda bu, kare başına onlarca milisaniye sürer.
// Pencere de sRGB sayılınca dönüşümü ekran kartı yapar; renkler aynı kalır. mac-ac.sh bu parçayı programla birlikte yükletir.
#include <dispatch/dispatch.h>
#include <mach-o/dyld.h>
#include <objc/message.h>
#include <objc/runtime.h>
#include <dlfcn.h>
#include <string.h>

typedef struct { double x, y, en, boy; } Dikdortgen;
typedef id (*Kurucu)(id, SEL, Dikdortgen, unsigned long, unsigned long, BOOL);

static Kurucu asilKurucu;

static id sRGBPencere(id pencere, SEL secici, Dikdortgen yer, unsigned long tur, unsigned long tampon, BOOL sonra)
{
    pencere = asilKurucu(pencere, secici, yer, tur, tampon, sonra);
    id uzay = ((id (*)(id, SEL))objc_msgSend)((id)objc_getClass("NSColorSpace"), sel_registerName("sRGBColorSpace"));
    ((void (*)(id, SEL, id))objc_msgSend)(pencere, sel_registerName("setColorSpace:"), uzay);
    return pencere;
}

static void kur(void *bos)
{
    Method kurucu = class_getInstanceMethod(objc_getClass("NSWindow"), sel_registerName("initWithContentRect:styleMask:backing:defer:"));
    if (!kurucu || asilKurucu) return;
    asilKurucu = (Kurucu)method_getImplementation(kurucu);
    method_setImplementation(kurucu, (IMP)sRGBPencere);
}

// Parça Wine'ın penceresiz yardımcı süreçlerine de yüklenir; orada hiçbir şey yapmaz.
static void dosyaYuklendi(const struct mach_header *baslik, intptr_t kayma)
{
    Dl_info bilgi;
    if (dladdr(baslik, &bilgi) && bilgi.dli_fname && strstr(bilgi.dli_fname, "winemac.so")) dispatch_async_f(dispatch_get_main_queue(), NULL, kur);
}

__attribute__((constructor)) static void basla(void) { _dyld_register_func_for_add_image(dosyaYuklendi); }
