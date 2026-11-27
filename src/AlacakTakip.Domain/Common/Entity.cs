namespace AlacakTakip.Domain.Common;

/// <summary>
/// Tüm entity'lerin ortak tabanı. Kimlik (Id) entity'nin kendisi tarafından üretilir;
/// veritabanına gitmeden önce bilinir. Version 7 GUID zamana göre sıralı olduğu için
/// SQL Server'da clustered index parçalanmasını azaltır.
/// </summary>
public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}
