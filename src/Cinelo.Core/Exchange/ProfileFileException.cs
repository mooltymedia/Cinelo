namespace Cinelo.Core.Exchange;

public sealed class ProfileFileException(string message, Exception? innerException = null) : Exception(message, innerException);
