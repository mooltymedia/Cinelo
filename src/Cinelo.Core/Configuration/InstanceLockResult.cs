namespace Cinelo.Core.Configuration;

public sealed record InstanceLockResult(InstanceLock? Lock, bool ExistingWasShown);
