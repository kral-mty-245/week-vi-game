using System.Collections.Generic;

namespace ViceCity
{
    /// <summary>The messages in the phones of the story: they differ between Kaan and NOMI and grow with the chapters.</summary>
    public partial class StoryMode
    {
        // after this mission, whose phone (0 Kaan, 1 NOMI, 2 both), sender, text
        static readonly string[][] Texts =
        {
            new[] { "", "0", "BANKA", "Sayın müşterimiz, dükkânınıza ait kredi sözleşmesi feshedilmiştir." },
            new[] { "", "1", "BANKA", "Annenize ait borç dosyası tarafınıza devredilmiştir. Son ödeme tarihi geçti." },
            new[] { "soygun", "0", "NOMI", "Eve vardım. Levyeni bende unuttun sandım, meğer sende kalmış. Şükür." },
            new[] { "soygun", "1", "KAAN", "Rampadaki çığlığın hâlâ kulağımda. İyi geceler ortak." },
            new[] { "haciz", "0", "NOMI", "Kanepen kısa. Ayaklarım dışarıda. Yine de iyi." },
            new[] { "haciz", "1", "RIFAT EFENDİ", "Evladım Daire 6 duruyor. Bakmak istersen anahtar bende." },
            new[] { "siparis", "2", "CEMAL USTA", "Koleksiyoncu bayıldı arabalara. Yeni iş çıkarsa ararım." },
            new[] { "kuyumcu", "2", "HABERLER", "Sahte pırlanta satan kuyumcu soyuldu. Mağdurlar: 'Kim yaptıysa ellerine sağlık.'" },
            new[] { "kum", "1", "KAAN", "Baklava aldım. Yarısını yolda yedim, nakliye ücreti." },
            new[] { "muze", "1", "NOT DEFTERİ", "Ortaköy, İstanbul. Deniz, cami, köprü. Bir gün." },
            new[] { "muze", "0", "BİLİNMEYEN NUMARA", "Heykelciğim nerede? V.K." },
            new[] { "liman", "2", "BİLİNMEYEN NUMARA", "Defter yanan şeydir. Siz de öyle. V.K." },
            new[] { "daire6", "1", "RIFAT EFENDİ", "Sabah güneşi salona vuruyor mu? Demiştim!" },
            new[] { "daire6", "0", "NOMI", "Duvarıma vurma, uyuyorum. Komşu olmak böyle bir şeymiş." },
            new[] { "kacis", "2", "HABERLER", "Los Angeles'ın en çok aranan ikilisi denizde kayboldu. Arama durduruldu." },
            new[] { "karaya", "2", "MUHTAR NEVZAT", "Su faturası gelirse korkmayın, o eski borç değil. Hoş geldiniz." },
            new[] { "kasap", "0", "HASAN USTA", "Yarın yedide. Önlüğün hazır, isminizi işlettim." },
            new[] { "kasap", "1", "HASAN USTA", "Köfteyi beğenmişsin, tarifi gizli. Yavaş yavaş öğretirim." },
            new[] { "mahalle", "1", "EMİR", "abi yarın maç var gelcen mi lütfen lütfen" },
            new[] { "aglar", "2", "BALIKÇI TEMEL", "O sandığı unuttum ben. Siz de unutun. Ama dikkat edin." },
            new[] { "harac", "2", "HASAN USTA", "Elleriniz iyileşti mi? Merhem bıraktım kapınıza." },
            new[] { "defter", "2", "KOMİSER SELMA", "Meydanda, gece on bir. Ben yakınınızda olacağım." },
            new[] { "hesap", "2", "KOMİSER SELMA", "Karan konuşuyor. Dosyanız masamda. Kararınızı bekliyorum." },
            new[] { "yemek", "0", "NOMI", "Uyuyor musun? Ben de uyuyamıyorum." },
            new[] { "yemek", "1", "KAAN", "Yarın sekizde iskele. Simit alırım." },
            new[] { "vapur", "0", "KARTPOSTAL", "Bir duvarda bir çizgi var. Altında: 'Kaldığım yer. Şimdilik.'  N." },
        };

        public static List<string[]> PhoneLines()
        {
            List<string[]> l = new List<string[]>(); int me = CharacterSwitch.ActiveIndex;
            for (int i = Texts.Length - 1; i >= 0; i--) { string[] t = Texts[i]; if ((t[0] == "" || I != null && I.Done(t[0])) && (t[1] == "2" || t[1] == me.ToString())) l.Add(new[] { t[2], t[3] }); }
            return l;
        }
    }
}
