using AlacakTakip.API.Webhooks;

namespace AlacakTakip.UnitTests.Webhooks;

public class WebhookSignatureVerifierTests
{
    private const string Secret = "test-secret-en-az-32-byte-uzunlugunda-olmali!";
    private const string Body = """{"eventId":"evt_1","type":"payment.succeeded"}""";
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly WebhookSignatureVerifier _verifier =
        new(new WebhookOptions { Secret = Secret, ToleranceSeconds = 300 }, new FixedTimeProvider(Now));

    [Fact]
    public void Dogru_imza_kabul_edilir()
    {
        var timestamp = Now.ToUnixTimeSeconds();
        var signature = WebhookSignatureVerifier.ComputeSignature(Secret, timestamp, Body);

        Assert.Equal(WebhookVerificationResult.Valid, _verifier.Verify(signature, timestamp.ToString(), Body));
    }

    [Fact]
    public void Govdesi_degistirilmis_istek_reddedilir()
    {
        var timestamp = Now.ToUnixTimeSeconds();
        var signature = WebhookSignatureVerifier.ComputeSignature(Secret, timestamp, Body);
        var tampered = Body.Replace("evt_1", "evt_2");

        Assert.Equal(WebhookVerificationResult.InvalidSignature, _verifier.Verify(signature, timestamp.ToString(), tampered));
    }

    [Fact]
    public void Yanlis_anahtarla_imzalanmis_istek_reddedilir()
    {
        var timestamp = Now.ToUnixTimeSeconds();
        var signature = WebhookSignatureVerifier.ComputeSignature("baska-bir-anahtar-ama-yine-32-byte-uzun!!", timestamp, Body);

        Assert.Equal(WebhookVerificationResult.InvalidSignature, _verifier.Verify(signature, timestamp.ToString(), Body));
    }

    [Fact]
    public void Bes_dakikadan_eski_istek_replay_olarak_reddedilir()
    {
        var oldTimestamp = Now.AddMinutes(-10).ToUnixTimeSeconds();
        var signature = WebhookSignatureVerifier.ComputeSignature(Secret, oldTimestamp, Body);

        Assert.Equal(WebhookVerificationResult.Expired, _verifier.Verify(signature, oldTimestamp.ToString(), Body));
    }

    [Fact]
    public void Header_eksikse_reddedilir()
    {
        Assert.Equal(WebhookVerificationResult.MissingHeaders, _verifier.Verify(null, null, Body));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}