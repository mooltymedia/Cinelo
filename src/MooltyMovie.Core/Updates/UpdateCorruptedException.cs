using MooltyMovie.Core.Localization;

namespace MooltyMovie.Core.Updates;

public sealed class UpdateCorruptedException() : Exception(Strings.Update_Corrupted);
