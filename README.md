# WinOnarim: Windows Sorun Giderici

Windows 10 ve 11 bilgisayarlarda sık görülen yazılımsal sorunları tek yerden tespit etmek ve onarmak için geliştirilmiş bir masaüstü uygulaması.

## Özellikler

- Tek tıkla tarama ve onaylı onarım
- Her işlem için ayrıntılı açıklama ve işlem kaydı
- Sistem sağlık puanı
- Türkçe ve İngilizce dil desteği
- Koyu, açık ve okyanus temaları

## Neleri kontrol eder?

| Alan | Kontroller |
|---|---|
| Sistem | Disk alanı, Windows Update, hata vererek durmuş hizmetler, başlangıç programları |
| Ağ | İnternet ve DNS bağlantısı, Windows Güvenlik Duvarı |
| Aygıtlar | Hatalı veya eksik sürücüler, ses ve yazdırma hizmetleri |
| Kararlılık | Uygulama çökmeleri, mavi ekran ve ani kapanma kayıtları |
| Uygulamalar | Uzun süredir kullanılmamış olabilecek programlar |

İsteğe bağlı işlemler: DISM ve SFC ile sistem onarımı, disk denetimi, ağ sıfırlama, saat eşitleme ve Microsoft Defender hızlı taraması.

## Derleme

Ek bir SDK gerekmez; Windows ile gelen .NET Framework 4.x derleyicisi kullanılır.

1. Depoyu indirin veya klonlayın.
2. `derle.bat` dosyasını çalıştırın.
3. Oluşan `WinOnarim.exe` dosyasını açın ve yönetici iznini onaylayın.

## Kullanım

1. **Yalnızca tara** ile bilgisayarın durumunu inceleyin.
2. Kartlardaki **Ayrıntılar** bağlantısından bulguları ve çalıştırılacak işlemleri okuyun.
3. Onarmak istediklerinizi işaretleyip **Seçilenleri onar** düğmesine basın.

**Tara ve onar** düğmesi bu adımları birleştirir ve onarımdan önce onayınızı ister.

## Dikkat

- Onarımdan önce önemli dosyalarınızı yedekleyin. Geri yükleme noktası her bilgisayarda oluşturulamayabilir.
- Yazdırma kuyruğu onarımı bekleyen yazdırma işlerini siler.
- Ağ sıfırlama özel ağ ayarlarını silebilir ve yeniden başlatma gerektirir.
- Kullanılmayan uygulama listesi bir tahmindir; hiçbir program kendiliğinden kaldırılmaz.
- Uygulama her sorunu çözemez ve donanım arızalarını onarmaz.

## Gizlilik

Uygulama rapor veya kullanım verisi göndermez. Yalnızca dil ve tema seçimini `%AppData%\WinOnarim.txt` dosyasında saklar. Bağlantı testi için `www.microsoft.com` adresi çözümlenir; bazı Windows onarım araçları da internete bağlanabilir.
