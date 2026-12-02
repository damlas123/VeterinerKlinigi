// =====================================================================
// jQuery Validate için Türkçe sayı biçimi.
// Varsayılan kurallar ondalık sayıyı "4.5" biçiminde bekler; uygulama tr-TR kültüründe
// çalıştığı için sunucu "4,5" biçimini kullanır. İstemci doğrulaması da virgülü kabul etmeli.
// Bu dosya _ValidationScriptsPartial içinde, doğrulama kütüphanelerinden SONRA yüklenir.
// =====================================================================
if ($.validator) {
    $.validator.methods.number = function (value, element) {
        return this.optional(element) || /^-?\d+(?:[.,]\d+)?$/.test(value);
    };
    $.validator.methods.range = function (value, element, param) {
        // Onay kutusu: [Range(typeof(bool), "true", "true")] → kutu işaretli olmalı.
        // jQuery Validate sınır değerlerini Number() ile sayıya çevirdiği için "true" NaN oluyor ve
        // işaretli kutu da hatalı sayılıyordu; bu yüzden beklenen değer doğrudan data-val özniteliğinden okunur.
        if (element.type === "checkbox") {
            var expected = String(element.getAttribute("data-val-range-min")).toLowerCase() === "true";
            return element.checked === expected;
        }
        var number = parseFloat(String(value).replace(",", "."));
        return this.optional(element) || (number >= param[0] && number <= param[1]);
    };
}

// HTML5 özniteliklerinden (min, max, step, type="email" ...) gelen kuralların varsayılan
// İngilizce mesajlarını Türkçeleştir. (DataAnnotations'tan gelen mesajlar zaten Türkçedir.)
if ($.validator) {
    $.extend($.validator.messages, {
        required: "Bu alan zorunludur.",
        email: "Lütfen geçerli bir e-posta adresi girin.",
        url: "Lütfen geçerli bir adres (URL) girin.",
        date: "Lütfen geçerli bir tarih girin.",
        number: "Lütfen geçerli bir sayı girin.",
        digits: "Lütfen sadece rakam girin.",
        equalTo: "Lütfen aynı değeri tekrar girin.",
        maxlength: $.validator.format("En fazla {0} karakter girebilirsiniz."),
        minlength: $.validator.format("En az {0} karakter girmelisiniz."),
        rangelength: $.validator.format("{0} ile {1} karakter arasında bir değer girin."),
        range: $.validator.format("{0} ile {1} arasında bir değer girin."),
        max: $.validator.format("En fazla {0} olabilir."),
        min: $.validator.format("En az {0} olmalıdır."),
        step: $.validator.format("Değer {0} ve katları olmalıdır.")
    });
}

// [NotInPast] (randevu tarihi) ve [NotInFuture] (doğum tarihi) kuralları.
// Sunucudaki karşılıkları: VeterinerKlinigi.Business/Validation/DateValidationAttributes.cs
// <input type="date"> değeri yyyy-MM-dd biçimindedir; bu biçimde metin karşılaştırması tarih sırasını verir.
if ($.validator && $.validator.unobtrusive) {
    var pvToday = function () {
        var d = new Date();
        var pad = function (n) { return (n < 10 ? "0" : "") + n; };
        return d.getFullYear() + "-" + pad(d.getMonth() + 1) + "-" + pad(d.getDate());
    };

    $.validator.addMethod("notinpast", function (value, element) {
        return this.optional(element) || value >= pvToday();
    });
    $.validator.addMethod("notinfuture", function (value, element) {
        return this.optional(element) || value <= pvToday();
    });
    $.validator.unobtrusive.adapters.addBool("notinpast");
    $.validator.unobtrusive.adapters.addBool("notinfuture");
}

// Saat alanları (step="900" = 15 dakikalık aralık): jQuery Validate "step" kuralını yalnızca sayılar için
// uygular; "09:00" değerini sayıya çeviremediği için her saati hatalı sayıyor ve
// "Değer 900 ve katları olmalıdır." diyerek müsaitlik / klinik saati formlarının kaydedilmesini engelliyordu.
// Saat alanlarında değer gece yarısından itibaren saniyeye çevrilip adımın katı olup olmadığına bakılır.
if ($.validator) {
    var pvOriginalStep = $.validator.methods.step;
    $.validator.methods.step = function (value, element, param) {
        if (element.type === "time" || /^\d{1,2}:\d{2}(:\d{2})?$/.test(value)) {
            if (this.optional(element)) {
                return true;
            }
            var parts = String(value).split(":");
            var seconds = (parseInt(parts[0], 10) || 0) * 3600 + (parseInt(parts[1], 10) || 0) * 60 + (parseInt(parts[2], 10) || 0);
            return seconds % Number(param) === 0;
        }
        return pvOriginalStep.call(this, value, element, param);
    };
    $.validator.messages.step = function (param, element) {
        if (element && (element.type === "time" || /^\d{1,2}:\d{2}/.test(element.value))) {
            return "Saat " + (Number(param) / 60) + " dakikalık aralıklarla seçilmelidir (ör. 09:00, 09:15).";
        }
        return $.validator.format("Değer {0} ve katları olmalıdır.", param);
    };
}
