using FitnesClub.Generator;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddSingleton<SpecializationGenerator>();

var app = builder.Build();
app.MapDefaultEndpoints();

var apiAddress = app.Configuration["ApiAddress"];
if (string.IsNullOrWhiteSpace(apiAddress))
{
    Console.Error.WriteLine("Не задан адрес API в настройке ApiAddress.");
    return 1;
}

await app.StartAsync();
try
{
    var generator = app.Services.GetRequiredService<SpecializationGenerator>();
    return await generator.SendAsync(apiAddress);
}
finally
{
    await app.StopAsync();
}