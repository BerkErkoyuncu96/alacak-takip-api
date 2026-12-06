namespace AlacakTakip.IntegrationTests.Infrastructure;

/// <summary>Bu koleksiyondaki tüm test sınıfları tek bir ApiFactory (tek container seti) paylaşır.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}