using AlacakTakip.Domain.Common;

namespace AlacakTakip.UnitTests.Domain;

public class MoneyTests
{
    [Fact]
    public void Kurusa_yuvarlar()
    {
        var money = Money.Try(10.005m);

        Assert.Equal(10.01m, money.Amount);
    }

    [Fact]
    public void Ayni_deger_ve_para_birimi_esittir()
    {
        Assert.Equal(Money.Try(100m), new Money(100m, "try"));
    }

    [Fact]
    public void Farkli_para_birimleri_toplanamaz()
    {
        var tl = Money.Try(100m);
        var usd = new Money(100m, "USD");

        Assert.Throws<DomainException>(() => tl + usd);
    }
}
