// Programın Mac'teki görüntüsünü hızlandırır ve pencere çerçevesini programa uydurur. Wine'ı değiştirmez, yanına yüklenir.
//
// Wine, ekranda en küçük şey değişince bütün pencerenin resmini macOS'a yeniden verir. Retina ekranda bu, her karede
// beş milyon noktanın kopyalanması ve renginin dönüştürülmesi demektir. Burada resim ekran kartının doğrudan okuduğu
// üç ortak yüzeyde (IOSurface) tutulur, her karede yalnızca değişen parça yazılır. Başlık çubuğu da programın rengini alır.
//
// mac-yukle.c bu dosyayı yalnızca Wine pencere açtığında yükler.
#import <AppKit/AppKit.h>
#import <IOSurface/IOSurface.h>
#import <QuartzCore/QuartzCore.h>
#import <objc/runtime.h>

enum { YuzeyAdedi = 3 };

// Bir pencerenin ortak yüzeyleri ve her yüzeye henüz yazılmamış bölge.
@interface FAEkran : NSObject {
@public
    size_t en, boy;
    IOSurfaceRef yuzey[YuzeyAdedi];
    CGContextRef tuval[YuzeyAdedi];
    CGRect bekleyen[YuzeyAdedi];
    CGRect kirli;
    int son;
    uint32_t serit;
}
@end

@implementation FAEkran
- (void)bosalt
{
    for (int i = 0; i < YuzeyAdedi; i++) {
        if (tuval[i]) CGContextRelease(tuval[i]);
        if (yuzey[i]) CFRelease(yuzey[i]);
        tuval[i] = NULL;
        yuzey[i] = NULL;
    }
}

- (BOOL)boyutla:(size_t)yeniEn boy:(size_t)yeniBoy
{
    [self bosalt];
    en = yeniEn;
    boy = yeniBoy;
    serit = 0;
    CGColorSpaceRef renk = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    CFPropertyListRef renkBilgisi = CGColorSpaceCopyPropertyList(renk);
    size_t satir = IOSurfaceAlignProperty(kIOSurfaceBytesPerRow, en * 4);
    NSDictionary *ozellik = @{(id)kIOSurfaceWidth: @(en), (id)kIOSurfaceHeight: @(boy), (id)kIOSurfaceBytesPerElement: @4, (id)kIOSurfaceBytesPerRow: @(satir), (id)kIOSurfacePixelFormat: @((unsigned)'BGRA')};
    BOOL tamam = YES;
    for (int i = 0; i < YuzeyAdedi; i++) {
        yuzey[i] = IOSurfaceCreate((CFDictionaryRef)ozellik);
        if (yuzey[i]) {
            if (renkBilgisi) IOSurfaceSetValue(yuzey[i], CFSTR("IOSurfaceColorSpace"), renkBilgisi);
            // Windows yazı çizerken saydamlık baytını sıfırlar; saydam tuvale opak resim çizilince o bayt dolar, yazılar kaybolmaz.
            tuval[i] = CGBitmapContextCreate(IOSurfaceGetBaseAddress(yuzey[i]), en, boy, 8, satir, renk, kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little);
        }
        if (!tuval[i]) tamam = NO;
        else CGContextSetInterpolationQuality(tuval[i], kCGInterpolationNone);
        bekleyen[i] = CGRectMake(0, 0, en, boy);
    }
    if (renkBilgisi) CFRelease(renkBilgisi);
    CGColorSpaceRelease(renk);
    if (!tamam) [self bosalt];
    return tamam;
}

- (void)dealloc
{
    [self bosalt];
    [super dealloc];
}
@end

static IMP asilGuncelle, asilKirlet, asilKurucu, asilKapat;
static Ivar resimAlani, sekilAlani, saydamAlani, cizildiAlani;
static char ekranAnahtari;

static FAEkran *ekranOf(NSView *gorunum)
{
    FAEkran *ekran = objc_getAssociatedObject(gorunum, &ekranAnahtari);
    if (!ekran) {
        ekran = [[FAEkran alloc] init];
        ekran->kirli = CGRectInfinite;
        objc_setAssociatedObject(gorunum, &ekranAnahtari, ekran, OBJC_ASSOCIATION_RETAIN_NONATOMIC);
        [ekran release];
    }
    return ekran;
}

static void kirlet(NSView *self, SEL secici, NSRect yer)
{
    FAEkran *ekran = ekranOf(self);
    ekran->kirli = CGRectUnion(ekran->kirli, yer);
    ((void (*)(id, SEL, NSRect))asilKirlet)(self, secici, yer);
}

// Başlık çubuğu, hemen altındaki programın üst şeridiyle aynı renge bürünür; tema değişince o da değişir.
static void basligiBoya(NSWindow *pencere, FAEkran *ekran, int sira)
{
    if (!(pencere.styleMask & NSWindowStyleMaskTitled) || ekran->boy < 8) return;
    const uint8_t *taban = IOSurfaceGetBaseAddress(ekran->yuzey[sira]);
    uint32_t nokta = *(const uint32_t *)(taban + 2 * IOSurfaceGetBytesPerRow(ekran->yuzey[sira]) + (ekran->en / 3) * 4) | 0xFF000000;
    if (nokta == ekran->serit) return;
    ekran->serit = nokta;
    CGFloat k = ((nokta >> 16) & 255) / 255.0, y = ((nokta >> 8) & 255) / 255.0, m = (nokta & 255) / 255.0;
    pencere.titlebarAppearsTransparent = YES;
    pencere.backgroundColor = [NSColor colorWithSRGBRed:k green:y blue:m alpha:1];
    pencere.appearance = [NSAppearance appearanceNamed:0.3 * k + 0.6 * y + 0.1 * m < 0.5 ? NSAppearanceNameDarkAqua : NSAppearanceNameAqua];
}

static void guncelle(NSView *self, SEL secici)
{
    NSWindow *pencere = self.window;
    CGImageRef resim = (CGImageRef)object_getIvar(self, resimAlani);
    FAEkran *ekran = ekranOf(self);
    CALayer *katman = self.layer;
    // Wine'ın resmi 128'in katına yuvarlanır ve pencereden büyük olur; görünen parça sol üst köşesidir.
    size_t resimEn = resim ? CGImageGetWidth(resim) : 0, resimBoy = resim ? CGImageGetHeight(resim) : 0;
    size_t en = lround(katman.bounds.size.width * katman.contentsScale), boy = lround(katman.bounds.size.height * katman.contentsScale);
    ptrdiff_t saydam = ivar_getOffset(saydamAlani), cizildi = ivar_getOffset(cizildiAlani);
    BOOL uygun = resim && pencere.contentView == self && [pencere isKindOfClass:objc_getClass("WineWindow")]
        && !object_getIvar(self, sekilAlani) && CGImageGetAlphaInfo(resim) == kCGImageAlphaNoneSkipFirst
        && !*((char *)pencere + saydam) && *((char *)pencere + cizildi)
        && en > 0 && boy > 0 && resimEn >= en && resimBoy >= boy;
    if (!uygun || ((ekran->en != en || ekran->boy != boy || !ekran->yuzey[0]) && ![ekran boyutla:en boy:boy])) {
        // İlk çizim, saydam ya da biçimli pencere: Wine'ın kendi yolu. Sonraki kare bütünüyle yeniden yazılır.
        ekran->kirli = CGRectInfinite;
        ((void (*)(id, SEL))asilGuncelle)(self, secici);
        return;
    }

    CGRect tam = CGRectMake(0, 0, en, boy);
    CGFloat olcek = katman.contentsScale;
    CGRect kirli = CGRectIsInfinite(ekran->kirli) || CGRectIsNull(ekran->kirli) ? tam
        : CGRectIntersection(CGRectIntegral(CGRectMake(ekran->kirli.origin.x * olcek, ekran->kirli.origin.y * olcek, ekran->kirli.size.width * olcek, ekran->kirli.size.height * olcek)), tam);
    ekran->kirli = CGRectNull;
    for (int i = 0; i < YuzeyAdedi; i++) ekran->bekleyen[i] = CGRectUnion(ekran->bekleyen[i], kirli);

    // Ekran kartının o an okumadığı bir yüzey seçilir; aynı yüzeyi yeniden vermek değişikliği göstermez.
    int sira = (ekran->son + 1) % YuzeyAdedi;
    for (int i = 0; i < YuzeyAdedi - 1 && IOSurfaceIsInUse(ekran->yuzey[sira]); i++) {
        int aday = (sira + 1) % YuzeyAdedi;
        if (aday == ekran->son) break;
        sira = aday;
    }
    CGRect yaz = ekran->bekleyen[sira];
    if (!CGRectIsEmpty(yaz)) {
        IOSurfaceLock(ekran->yuzey[sira], 0, NULL);
        CGContextRef tuval = ekran->tuval[sira];
        CGContextSaveGState(tuval);
        CGContextClipToRect(tuval, CGRectMake(yaz.origin.x, boy - CGRectGetMaxY(yaz), yaz.size.width, yaz.size.height));
        CGContextSetBlendMode(tuval, kCGBlendModeCopy);
        CGContextDrawImage(tuval, CGRectMake(0, (CGFloat)boy - resimBoy, resimEn, resimBoy), resim);
        CGContextRestoreGState(tuval);
        basligiBoya(pencere, ekran, sira);
        IOSurfaceUnlock(ekran->yuzey[sira], 0, NULL);
    }
    ekran->bekleyen[sira] = CGRectNull;
    ekran->son = sira;
    katman.opaque = YES;
    katman.contents = (id)ekran->yuzey[sira];
}

// Pencere de sRGB sayılınca renk dönüşümünü işlemci değil ekran kartı yapar.
static id sRGBPencere(id pencere, SEL secici, NSRect yer, NSUInteger tur, NSUInteger tampon, BOOL sonra)
{
    pencere = ((id (*)(id, SEL, NSRect, NSUInteger, NSUInteger, BOOL))asilKurucu)(pencere, secici, yer, tur, tampon, sonra);
    [pencere setColorSpace:[NSColorSpace sRGBColorSpace]];
    return pencere;
}

// macOS kapanan pencerenin kaydını bir süre daha tutabiliyor; onlarca megabaytlık yüzeyler onunla birlikte beklemesin.
static void kapat(NSWindow *pencere, SEL secici)
{
    NSView *gorunum = pencere.contentView;
    FAEkran *ekran = objc_getAssociatedObject(gorunum, &ekranAnahtari);
    ((void (*)(id, SEL))asilKapat)(pencere, secici);
    if (!ekran) return;
    gorunum.layer.contents = nil;
    [ekran bosalt];
}

static IMP degistir(Class sinif, SEL secici, IMP yeni)
{
    Method yontem = class_getInstanceMethod(sinif, secici);
    IMP asil = method_getImplementation(yontem);
    // Üst sınıftan gelen yöntem yalnızca bu sınıf için değişsin.
    if (!class_addMethod(sinif, secici, yeni, method_getTypeEncoding(yontem))) method_setImplementation(yontem, yeni);
    return asil;
}

__attribute__((constructor)) static void kur(void)
{
    asilKurucu = degistir([NSWindow class], @selector(initWithContentRect:styleMask:backing:defer:), (IMP)sRGBPencere);
    Class gorunum = objc_getClass("WineContentView"), pencere = objc_getClass("WineWindow");
    if (!gorunum || !pencere) return;
    asilKapat = degistir(pencere, @selector(close), (IMP)kapat);
    resimAlani = class_getInstanceVariable(gorunum, "colorImage");
    sekilAlani = class_getInstanceVariable(gorunum, "shapeImage");
    saydamAlani = class_getInstanceVariable(pencere, "usePerPixelAlpha");
    cizildiAlani = class_getInstanceVariable(pencere, "drawnSinceShown");
    // Başka bir Wine sürümünde bu alanlar yoksa yalnızca renk ayarı kalır, görüntü Wine'ın kendi yolundan gider.
    if (!resimAlani || !sekilAlani || !saydamAlani || !cizildiAlani) return;
    asilKirlet = degistir(gorunum, @selector(setNeedsDisplayInRect:), (IMP)kirlet);
    asilGuncelle = degistir(gorunum, @selector(updateLayer), (IMP)guncelle);
}
