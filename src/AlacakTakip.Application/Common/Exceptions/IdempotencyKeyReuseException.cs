namespace AlacakTakip.Application.Common.Exceptions;

/// <summary>
/// Aynı Idempotency-Key, ilk istekten farklı içerikle tekrar gönderildi.
/// Sessizce eski sonucu dönmek istemciyi yanıltır (999 TL gönderdiğini sanıp 1.500 TL'lik kaydı görür); açıkça reddedilir.
/// </summary>
public sealed class IdempotencyKeyReuseException()
    : Exception("Bu Idempotency-Key daha önce farklı içerikli bir istek için kullanılmış. Her yeni işlem için yeni bir anahtar üretin.");