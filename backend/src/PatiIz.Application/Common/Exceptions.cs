namespace PatiIz.Application.Common;

/// <summary>Kayıt bulunamadı veya çağıranın erişimi yok (varlığı sızdırmamak için ikisi aynı yanıtı alır).</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>Yüklenen görsel kabul edilmedi. 400 olarak eşlenir.</summary>
public sealed class InvalidImageException(string message) : Exception(message);

/// <summary>Nesne deposuna ulaşılamadı. 503 olarak eşlenir.</summary>
public sealed class StorageUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Kayıt başka bir istekle aynı anda değişti. 409 olarak eşlenir.</summary>
public sealed class ConcurrencyConflictException(string message) : Exception(message);
