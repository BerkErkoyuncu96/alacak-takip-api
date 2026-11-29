namespace AlacakTakip.Application.Common.Exceptions;

public sealed class NotFoundException(string resource, object key)
    : Exception($"{resource} bulunamadı (Id: {key}).");
