using FitnesClub.Contracts.Specializations;
using FitnesClub.Domain.Entities;
using FitnesClub.Domain.Interfaces;
using Grpc.Core;

namespace FitnesClub.Api.GrpcServices;

/// <summary>
/// Принимает поток специализаций по gRPC и сохраняет их в репозитории.
/// </summary>
/// <param name="repository">Репозиторий для сохранения специализаций.</param>
public class SpecializationImportService(IRepository<Specialization, Guid> repository)
	: SpecializationImport.SpecializationImportBase
{
    /// <summary>
    /// Сохраняет специализации из входящего потока и возвращает количество сохранённых записей.
    /// </summary>
    /// <param name="requestStream">Поток специализаций от генератора.</param>
    /// <param name="context">Контекст gRPC-вызова.</param>
    /// <returns>Ответ с количеством сохранённых специализаций.</returns>
    public override async Task<ImportReply> Import(
		IAsyncStreamReader<SpecializationRequest> requestStream,
		ServerCallContext context)
	{
		var savedCount = 0;

		await foreach (var request in requestStream.ReadAllAsync(context.CancellationToken))
		{
			var name = request.Name.Trim();

			if (name.Length == 0)
			{
				throw new RpcException(new Status(
					StatusCode.InvalidArgument,
					"Название специализации обязательно."));
			}

			await repository.CreateAsync(new Specialization { Name = name });
			savedCount++;
		}

		return new ImportReply { SavedCount = savedCount };
	}
}