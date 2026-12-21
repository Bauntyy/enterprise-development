using FitnesClub.Contracts.Trainers;

namespace FitnesClub.Contracts.Analytics;

/// <summary>
/// Информация о популярном тренере с количеством проведенных занятий.
/// </summary>
/// <param name="Trainer">Данные тренера.</param>
/// <param name="BookingsCount">Количество записей на тренировки.</param>
public record PopularTrainerDto(
    TrainerDto Trainer,
    int BookingsCount
);