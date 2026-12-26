namespace VoiceCloning.Application.Common;

/// <summary>Raised when a competing write invalidates a change.</summary>
public sealed class ConcurrentUpdateException(Exception? inner = null) : Exception("The record was changed concurrently.", inner);
