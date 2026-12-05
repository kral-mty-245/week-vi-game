using System.Collections.Generic;
using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Story expansion (3.5.0): ten new Act 1 missions slotted between the original fifteen.
    /// Saves store the mission id, so inserting missions never shifts anyone's progress.
    /// </summary>
    public static partial class GameData
    {
        /// <summary>The original 3.4 story order: maps index-only saves to mission ids.</summary>
        public static readonly string[] LegacyMissionOrder =
        {
            "m01_arrival", "m02_first_shift", "m03_courier", "m04_neon_nights", "m05_garage_heist",
            "m06_getaway", "m07_old_master", "m08_red_dogs", "m09_jewel_job", "m10_rival_gang",
            "m11_empire", "m12_stock_market", "m13_betrayal", "m14_blood_beach", "m15_last_wave"
        };

        static void InsertAfter(string afterId, MissionDef m)
        {
            int i = MissionIndex(afterId);
            if (i < 0) Missions.Add(m); else Missions.Insert(i + 1, m);
        }

        static void AddStoryExpansion()
        {
            const string P = "{AD}";

            // ---------------------------------------------------------------- after "Gece Otobüsü"
            var a = M("m01b_old_block", 1, "Eski Mahalle", "Herkes seni unutmuş. Biri hariç.", 700, 140, V(30, 11));
            a.description = "Mira seni eski mahalleye götürüyor. Dört yılda şehir büyümüş, kuzeyde yepyeni bir bulvar açılmış.";
            a.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Mira'nın arabasına bin", V(30, 11), 40f, 1) { vehicle = "coupe" });
            a.objectives.Add(O(ObjectiveType.Goto, "Little Havana'ya, eski mahalleye sür", V(-270, 11), 6f));
            a.objectives.Add(O(ObjectiveType.Interact, "Eski dostun Paco ile konuş", V(-270, 11), 4f));
            a.objectives.Add(O(ObjectiveType.Goto, "Kuzeydeki yeni Neon Bulvarı'nı gör", V(30, 611), 8f));
            a.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 5f));
            a.intro.Add(new DialogueLine("MİRA", "Hadi, sana şehri yeniden göstereyim. Dört yılda çok şey değişti, " + P + "."));
            a.intro.Add(new DialogueLine(P, "Eski mahalle hâlâ duruyor mu?"));
            a.intro.Add(new DialogueLine("MİRA", "Duruyor. Ama kimse seni hatırlamıyor. Neredeyse kimse."));
            a.outro.Add(new DialogueLine("PACO", "Vay vay, hayalet geri dönmüş! Dikkat et evlat, Vega artık her köşede. Kuzeydeki yeni bulvar bile onun."));
            a.outro.Add(new DialogueLine("MİRA", "Neon Bulvarı... Eskiden burası bataklıktı. Şimdi bak, şehir bile yeni bir hayata başlamış."));
            a.outro.Add(new DialogueLine(P, "Belki biz de başlarız."));
            InsertAfter("m01_arrival", a);

            // ---------------------------------------------------------------- after "Temiz Sayfa"
            var b = M("m02b_thief", 1, "Market Hırsızı", "Teo'nun kasası, senin bacakların", 900, 180, V(90, 11));
            b.description = "Teo'nun marketine bir kapkaççı daldı ve günün hasılatıyla kaçtı. Teo polisi aramıyor. Seni arıyor.";
            b.objectives.Add(O(ObjectiveType.Interact, "Teo'yu dinle", V(90, 11), 4f));
            b.objectives.Add(new ObjectiveDef(ObjectiveType.Kill, "Kapkaççıları yakala", V(150, 71), 6f, 2));
            b.objectives.Add(O(ObjectiveType.Goto, "Hasılatı markete geri getir", V(90, 11), 4.5f));
            b.intro.Add(new DialogueLine("TEO", "Çocuk kasayı kaptı, arkadaşı da kapıda bekliyordu. Polisi ararsam soru sorarlar. Sen soru sormazsın, değil mi?"));
            b.intro.Add(new DialogueLine(P, "Sormam. Ama cevap alırım."));
            b.outro.Add(new DialogueLine("TEO", "Kuruşu kuruşuna, yine. Seni işe almakla hata etmemişim."));
            InsertAfter("m02_first_shift", b);

            var c = M("m02c_delivery", 1, "Teslimat Turu", "Dört adres, tek araba, az zaman", 1200, 220, V(90, 11));
            c.description = "Teo'nun müşterileri şehrin dört bir yanında. Siparişler sıcakken yetişmeli; biri yeni Vice Heights'ta.";
            c.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Teslimat minibüsüne bin", V(90, 11), 40f, 1) { vehicle = "minivan" });
            c.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Washington Beach'e teslimat", V(-210, 191), 6f) { timeLimit = 90f });
            c.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Ocean Beach'e teslimat", V(270, -49), 6f) { timeLimit = 110f });
            c.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Vice Heights'taki gökdelene teslimat", V(330, 731), 7f) { timeLimit = 150f });
            c.objectives.Add(O(ObjectiveType.Goto, "Markete dön", V(90, 11), 5f));
            c.intro.Add(new DialogueLine("TEO", "Dört sipariş. Biri Vice Heights'ta, o yeni zengin mahallesinde. Bahşiş vermezler ama şikâyet ederler."));
            c.outro.Add(new DialogueLine("TEO", "Vice Heights'taki adam ne dedi? 'Vega Bey de buradan alışveriş yapsın mı?' diye sormuş. Şehirde herkes onun adını anıyor."));
            InsertAfter("m02b_thief", c);

            // ---------------------------------------------------------------- after "Küçük Bir İş"
            var d = M("m03b_rico_interest", 1, "Rico'nun Faizi", "Motelin kapısı çalınıyor", 1800, 300, V(30, 11));
            d.description = "Rico faizin geciktiğini düşünüyor. Adamları motelde, Mira içeride.";
            d.objectives.Add(O(ObjectiveType.Goto, "Motele yetiş, Mira tehlikede", V(30, 11), 6f));
            d.objectives.Add(new ObjectiveDef(ObjectiveType.Kill, "Rico'nun adamlarını etkisiz hale getir", V(30, 11), 6f, 3));
            d.objectives.Add(O(ObjectiveType.Interact, "Mira'nın iyi olduğundan emin ol", V(30, 11), 4f));
            d.objectives.Add(new ObjectiveDef(ObjectiveType.EscapeWanted, "Silah sesleri polisi çağırdı! Kurtul", V(30, 11), 0f, 0) { wanted = 2 });
            d.intro.Add(new DialogueLine("MİRA", P + "! Motelin önünde üç adam var, kapıyı yumrukluyorlar!"));
            d.outro.Add(new DialogueLine("MİRA", "Ben iyiyim. Ama Rico bunu unutmaz."));
            d.outro.Add(new DialogueLine(P, "Ben de unutmam."));
            InsertAfter("m03_courier", d);

            var e = M("m03c_night_race", 1, "Gece Yarışı", "Borcu yarışla sil", 2200, 340, V(30, 71));
            e.description = "Rico bir teklifle geliyor: Neon Bulvarı'na kadar bir yarış. Kazanırsan faiz silinir. Kaybedersen arabanı alır.";
            e.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Yarış arabasına bin", V(30, 71), 40f, 1) { vehicle = "sport" });
            e.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Kontrol noktası 1", V(0, 240), 9f) { timeLimit = 35f });
            e.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Kontrol noktası 2", V(0, 480), 9f) { timeLimit = 30f });
            e.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Neon Bulvarı'nda bitiş", V(240, 600), 9f) { timeLimit = 35f });
            e.objectives.Add(new ObjectiveDef(ObjectiveType.Evade, "Rico kaybetmeyi sevmez! Adamlarından kurtul", V(240, 600), 0f, 2) { vehicle = "sport" });
            e.intro.Add(new DialogueLine("RICO", "Bir yarış. Buradan Neon Bulvarı'na. Kazanırsan faiz yok. Kaybedersen o güzel arabayı bana bırakırsın."));
            e.intro.Add(new DialogueLine(P, "Kemerini bağla, Rico."));
            e.outro.Add(new DialogueLine("RICO", "Hile yaptın! Neyse... faiz silindi. Ama borç duruyor, unutma."));
            InsertAfter("m03b_rico_interest", e);

            // ---------------------------------------------------------------- after "Neon ve Kurşun"
            var f = M("m04b_nia_test", 1, "Nia'nın Sınavı", "Üç kamera, tek gece", 2400, 380, V(30, 71));
            f.description = "Nia kimseyle bedavaya çalışmaz. Önce şehrin üç kamerasına onun küçük cihazlarını yerleştirmen gerekiyor.";
            f.objectives.Add(O(ObjectiveType.Interact, "Nia ile konuş", V(30, 71), 4f));
            f.objectives.Add(O(ObjectiveType.Goto, "Banka bloğundaki kameraya cihaz tak", V(30, -169), 4f));
            f.objectives.Add(O(ObjectiveType.Goto, "Downtown kavşağındaki kameraya cihaz tak", V(-150, -169), 4f));
            f.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Limandaki kameraya cihaz tak", V(270, -289), 4f) { timeLimit = 120f });
            f.objectives.Add(new ObjectiveDef(ObjectiveType.EscapeWanted, "Son kamera seni gördü! Polisten kurtul", V(270, -289), 0f, 0) { wanted = 2 });
            f.objectives.Add(O(ObjectiveType.Interact, "Kulüpte Nia'ya rapor ver", V(30, 71), 4f));
            f.intro.Add(new DialogueLine("NİA", "Mira senden çok bahsediyor. Ben söze değil işe bakarım. Üç kamera, üç cihaz. Yakalanırsan seni tanımıyorum."));
            f.outro.Add(new DialogueLine("NİA", "Fena değil. Artık şehrin üç gözü benim. Sonuncusunda biraz telaşlandın ama... geçtin."));
            f.outro.Add(new DialogueLine(P, "Yani ekipte misin?"));
            f.outro.Add(new DialogueLine("NİA", "Ekip mi? Ne ekibi? ...Tamam, belki."));
            InsertAfter("m04_neon_nights", f);

            var g = M("m04c_beach_party", 1, "Plaj Partisi", "Vega'nın adamını takip et", 2600, 400, V(30, 71));
            g.description = "Vega'nın garaj sorumlusu plaj partisinde. Garajın kodu onun cebinde. Parti bitince arabasıyla kaçacak.";
            g.objectives.Add(O(ObjectiveType.Goto, "Büyük Sahil'deki partiye git", V(575, -120), 8f));
            g.objectives.Add(new ObjectiveDef(ObjectiveType.Destroy, "Garaj sorumlusunun arabasını durdur", V(575, -120), 0f, 1) { vehicle = "luxury", timeLimit = 200f });
            g.objectives.Add(O(ObjectiveType.Goto, "Kodu Mira'ya götür", V(30, 71), 5f));
            g.intro.Add(new DialogueLine("MİRA", "Adamın adı Lalo. Kırmızı gömlek, altın kolye, kötü dans. Kod onun telefonunda."));
            g.outro.Add(new DialogueLine("MİRA", "Kod bizde. Vega'nın garajı artık kapalı bir kapı değil."));
            InsertAfter("m04b_nia_test", g);

            var h = M("m04d_junkyard", 1, "Hurdalık", "Kaçış arabası lazım", 2000, 320, V(-90, 11));
            h.description = "Garaj işi için kimsenin aramayacağı bir araba gerekiyor. Sanayideki hurdalıkta tam aradığın şey var.";
            h.objectives.Add(O(ObjectiveType.Goto, "Sanayi bölgesindeki hurdalığa git", V(330, -409), 7f));
            h.objectives.Add(new ObjectiveDef(ObjectiveType.StealVehicle, "Hurdalıktaki 4x4'ü al", V(330, -409), 40f, 1) { vehicle = "pickup" });
            h.objectives.Add(new ObjectiveDef(ObjectiveType.Goto, "Arabayı garaja götür", V(-90, 11), 6f) { wanted = 1 });
            h.intro.Add(new DialogueLine("MİRA", "Süslü araba istemiyoruz. Çirkin, güçlü ve kimsenin hatırlamayacağı bir şey."));
            h.outro.Add(new DialogueLine("MİRA", "Çirkin. Mükemmel."));
            InsertAfter("m04c_beach_party", h);

            var k = M("m04e_prep", 1, "Son Hazırlık", "Rotayı temizle", 2800, 450, V(-90, 11));
            k.description = "Garaj işinin kaçış rotası limandan geçiyor. Vega'nın gözcüleri yolda.";
            k.objectives.Add(O(ObjectiveType.Goto, "Limana git", V(270, -289), 7f));
            k.objectives.Add(new ObjectiveDef(ObjectiveType.Kill, "Vega'nın gözcülerini etkisiz hale getir", V(330, -289), 8f, 4));
            k.objectives.Add(O(ObjectiveType.Goto, "Garaja dön", V(-90, 11), 5f));
            k.intro.Add(new DialogueLine("NİA", "Limanda dört gözcü var. Telsizleri açık. Onlar susarsa yarın gece yol bizim."));
            k.outro.Add(new DialogueLine("NİA", "Telsizler sustu. Yarın gece, " + P + ". Hazır ol."));
            InsertAfter("m04d_junkyard", k);

            // ---------------------------------------------------------------- after "Yanlış Gece"
            var s = M("m05b_interrogation", 1, "Sorgu Odası", "Salgado'nun ofisinden çık", 3000, 500, V(30, 11));
            s.description = "Salgado seni liman ofisine çağırıyor. Teklifini kabul ettin ama onun adamları buna pek inanmıyor.";
            s.objectives.Add(O(ObjectiveType.Goto, "Salgado'nun liman ofisine git", V(330, -289), 6f));
            s.objectives.Add(O(ObjectiveType.Interact, "Salgado ile konuş", V(330, -289), 4f));
            s.objectives.Add(new ObjectiveDef(ObjectiveType.Evade, "Salgado'nun adamları peşinde! Kurtul", V(330, -289), 0f, 2) { vehicle = "police" });
            s.objectives.Add(O(ObjectiveType.Goto, "Motel'e dön", V(30, 11), 5f));
            s.intro.Add(new DialogueLine("SALGADO", "Otur. Kahve? Hayır mı? İyi, zaten berbat."));
            s.intro.Add(new DialogueLine("SALGADO", "Bundan sonra benim için çalışıyorsun. Ama adamlarım seni sevmiyor. Kapıya kadar eşlik etmek istiyorlar."));
            s.outro.Add(new DialogueLine("MİRA", "Polis için mi çalışıyoruz şimdi? Bu şehir gerçekten tersine dönmüş."));
            s.outro.Add(new DialogueLine(P, "Polis için değil. Hayatta kalmak için."));
            InsertAfter("m05_garage_heist", s);
        }
    }
}
