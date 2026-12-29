using MooltyMovie.Server;
using MooltyMovie.Server.Players;

var role = new ConfigurationBuilder().AddEnvironmentVariables().AddCommandLine(args).Build()[PlayersServer.RoleKey];

await (role switch
{
    null or "" or MooltyMovieServer.Role => MooltyMovieServer.Create(args),
    PlayersServer.Role => PlayersServer.Create(args),
    _ => throw new InvalidOperationException($"Unknown role: {role}."),
}).RunAsync();
