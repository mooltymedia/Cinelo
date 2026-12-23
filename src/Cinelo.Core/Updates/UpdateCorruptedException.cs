using Cinelo.Core.Localization;

namespace Cinelo.Core.Updates;

public sealed class UpdateCorruptedException() : Exception(Strings.Update_Corrupted);
