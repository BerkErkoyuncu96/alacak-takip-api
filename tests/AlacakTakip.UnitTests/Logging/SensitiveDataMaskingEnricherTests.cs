using AlacakTakip.API.Logging;
using Serilog.Events;

namespace AlacakTakip.UnitTests.Logging;

public class SensitiveDataMaskingEnricherTests
{
    private readonly SensitiveDataMaskingEnricher _enricher = new();

    [Fact]
    public void Iban_ilk_ve_son_dort_karakter_haric_maskelenir()
    {
        var logEvent = Enrich(new LogEventProperty("Iban", new ScalarValue("TR330006100519786457841326")));

        Assert.Equal("TR33******************1326", ScalarOf(logEvent, "Iban"));
    }

    [Fact]
    public void Serbest_metindeki_bosluklu_iban_da_maskelenir()
    {
        var logEvent = Enrich(new LogEventProperty("Note",
            new ScalarValue("Ödeme TR33 0006 1005 1978 6457 8413 26 hesabından geldi")));

        Assert.Equal("Ödeme TR33******************1326 hesabından geldi", ScalarOf(logEvent, "Note"));
    }

    [Fact]
    public void Vergi_numarasinin_sadece_son_iki_hanesi_gorunur()
    {
        var logEvent = Enrich(new LogEventProperty("TaxNumber", new ScalarValue("1234567890")));

        Assert.Equal("********90", ScalarOf(logEvent, "TaxNumber"));
    }

    [Fact]
    public void Parola_tamamen_gizlenir()
    {
        var logEvent = Enrich(new LogEventProperty("Password", new ScalarValue("Maker123!")));

        Assert.Equal("***", ScalarOf(logEvent, "Password"));
    }

    [Fact]
    public void Nesnenin_icindeki_hassas_alanlar_da_maskelenir()
    {
        var command = new StructureValue(
        [
            new LogEventProperty("Title", new ScalarValue("Demo Ticaret A.Ş.")),
            new LogEventProperty("TaxNumber", new ScalarValue("1234567890")),
            new LogEventProperty("Password", new ScalarValue("gizli"))
        ], "CreateCustomerCommand");

        var logEvent = Enrich(new LogEventProperty("Request", command));

        var masked = (StructureValue)logEvent.Properties["Request"];
        var values = masked.Properties.ToDictionary(p => p.Name, p => ((ScalarValue)p.Value).Value);
        Assert.Equal("Demo Ticaret A.Ş.", values["Title"]);
        Assert.Equal("********90", values["TaxNumber"]);
        Assert.Equal("***", values["Password"]);
    }

    private LogEvent Enrich(LogEventProperty property)
    {
        var logEvent = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, MessageTemplate.Empty, [property]);
        _enricher.Enrich(logEvent, null!);
        return logEvent;
    }

    private static object? ScalarOf(LogEvent logEvent, string name) =>
        ((ScalarValue)logEvent.Properties[name]).Value;
}