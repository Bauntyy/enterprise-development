var builder = DistributedApplication.CreateBuilder(args);

var sqlServer = builder.AddSqlServer("sql");
if (builder.Configuration["Testing:Ephemeral"] != "true")
{
    sqlServer.WithDataVolume();
}

var db = sqlServer.AddDatabase("FitnesClubDb");

var api = builder.AddProject<Projects.FitnesClub_Api>("api")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health");

builder.AddProject<Projects.FitnesClub_Generator>("generator")
    .WithEnvironment("ApiAddress", api.GetEndpoint("https"))
    .WaitFor(api);

builder.Build().Run();