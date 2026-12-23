using Bogus;
using FitnesClub.Contracts.Specializations;
using Grpc.Net.Client;

namespace FitnesClub.Generator;

public class SpecializationGenerator
{
    public async Task<int> SendAsync(string apiAddress)
    {
        string[] directions =
        [
            "Йога",
            "Пилатес",
            "Стретчинг",
            "Силовой тренинг",
            "Функциональный тренинг"
        ];

        const int count = 5;
        var batchTag = Guid.NewGuid().ToString("N")[..8];
        var number = 0;

        var faker = new Faker<SpecializationRequest>()
            .RuleFor(request => request.Name,
                f => $"{f.PickRandom(directions)} ({batchTag}-{++number})");

        var address = new Uri(apiAddress);
        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
        {
            HttpHandler = new SocketsHttpHandler { UseProxy = !address.IsLoopback },
            DisposeHttpClient = true
        });
        var client = new SpecializationImport.SpecializationImportClient(channel);

        using var call = client.Import();

        for (var i = 0; i < count; i++)
        {
            var request = faker.Generate();
            await call.RequestStream.WriteAsync(request);
            Console.WriteLine($"Отправлено: {request.Name}");
        }

        await call.RequestStream.CompleteAsync();

        var reply = await call.ResponseAsync;
        Console.WriteLine($"Сервер сохранил {reply.SavedCount} из {count} специализаций.");

        return reply.SavedCount == count ? 0 : 1;
    }
}
