# Yerel Wireshark kayıtları

14 Aralık 2026’da Fedora 44 üzerinde Wireshark’ın `dumpcap` aracıyla `lo` arayüzünde kaydedildi. Yerel uygulamanın test istemcileri `127.0.0.1:6161` adresine bağlandı. Yakalama filtresi `tcp port 6161 and host 127.0.0.1` idi. Her kayıtta iki TCP akışı var. Fiziksel ağ deneyinin adımları [ana Wireshark rehberinde](../README.md) yer alıyor.

| Mod | Paket | Uygulama trafiğinde gözlem | Dosyalar |
|---|---:|---|---|
| Güvensiz | 52 | 25 ve 29 numaralı paketlerde `WIRESHARK_UNSECURE_METIN_01`. İki akışın JSON içeriğinden aynı 430 baytlık PDF çıkarıldı. | [pcapng](unsecure-mode.pcapng) · [Ekran görüntüsü](unsecure-wireshark.png) |
| Güvenli RSA | 84 | İki akışta da init, açık anahtar, yanıt ve ACK. Toplam 8 `secure-data` çerçevesi, her birinde 12 bayt nonce ve 32 bayt etiket. `WIRESHARK_SECURE_METIN_01` açık olarak bulunamadı. | [pcapng](secure-mode.pcapng) · [Ekran görüntüsü](secure-wireshark.png) |

Güvensiz kayıttan çıkarılan PDF tek sayfalık PDF 1.4 olarak açıldı. İki yönden çıkarılan dosyanın SHA-256 değeri `2ea1461404cfc116fe676e61cc7e27901562a40fc7877cd74eb9078e36997449`. Güvenli deneyde aynı metodun iki ayrı oturumuyla metin ve iki parçalı PDF aktarımı yapıldı. Test çalıştırıcısı sunucudaki ve alıcıdaki PDF’yi kaynak baytlarla karşılaştırdı.

Her arayüzde `dumpcap` yakalama kaybı 0 paket bildirdi. Yakalamaları yeniden incelemek için Wireshark’ta `tcp.stream eq 0` veya `tcp.stream eq 1` filtresiyle **Follow TCP Stream** kullanın. Yakalamalar ve ekran görüntüleri tek fiziksel bilgisayardaki deneyi gösterir. İki fiziksel bilgisayardaki sunucu ve istemci kayıtları teslim için bekliyor.
