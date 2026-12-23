using System.Net;
using System.Net.Http.Json;
using FitnesClub.Contracts.Analytics;
using FitnesClub.Contracts.Bookings;
using FitnesClub.Contracts.Members;
using FitnesClub.Contracts.Specializations;
using FitnesClub.Contracts.Trainers;
using FitnesClub.Data.Data;

namespace FitnesClub.IntegrationTests;

/// <summary>
/// Интеграционные тесты аналитических запросов и CRUD API через оркестратор .NET Aspire и БД MS SQL Server.
/// </summary>
public class AspireIntegrationTests(AspireAppFixture fixture) : IClassFixture<AspireAppFixture>
{
    private static readonly DateTime _testDate = new(2026, 9, 28, 12, 0, 0);

    [Fact]
    public async Task Generator_ShouldImportFiveSpecializationsViaGrpc()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        var result = await fixture.App.ResourceNotifications.WaitForResourceAsync(
            "generator", e => e.Snapshot.ExitCode.HasValue, timeout.Token);
        Assert.Equal(0, result.Snapshot.ExitCode);

        var all = await fixture.ApiClient.GetFromJsonAsync<List<SpecializationDto>>(
            "/api/Specializations", timeout.Token);
        Assert.NotNull(all);
        var imported = all.ExceptBy(DataSeeder.Specializations.Select(s => s.Id), s => s.Id).ToList();
        Assert.Equal(5, imported.Count);
        Assert.All(imported, item => Assert.False(string.IsNullOrWhiteSpace(item.Name)));
    }

    /// <summary>
    /// 1. Вывести информацию о всех тренерах, стаж работы которых не менее 5 лет (через API + БД).
    /// </summary>
    [Fact]
    public async Task GetExperiencedTrainers_ShouldReturnExpectedTrainersFromDatabase()
    {
        var expectedIds = new[]
        {
            DataSeeder.Trainers[0].Id,
            DataSeeder.Trainers[1].Id,
            DataSeeder.Trainers[2].Id,
            DataSeeder.Trainers[4].Id,
            DataSeeder.Trainers[6].Id,
            DataSeeder.Trainers[7].Id,
            DataSeeder.Trainers[8].Id
        };

        var response = await fixture.ApiClient.GetAsync(
            "/api/Analytics/experienced-trainers?minExperience=5",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var actual = await response.Content.ReadFromJsonAsync<List<TrainerDto>>(TestContext.Current.CancellationToken);
        Assert.NotNull(actual);
        Assert.Equal(expectedIds.OrderBy(id => id), actual.Select(t => t.Id).OrderBy(id => id));
    }

    /// <summary>
    /// 2.1. Проверить доступность зала: зал свободен, когда нет активного занятия.
    /// </summary>
    [Fact]
    public async Task CheckRoomAvailability_ShouldReturnTrue_WhenNoCurrentBookingInDatabase()
    {
        var roomName = Uri.EscapeDataString("Зал №1");
        var dateStr = Uri.EscapeDataString(_testDate.ToString("O"));

        var response = await fixture.ApiClient.GetAsync(
            $"/api/Analytics/room-availability?roomName={roomName}&dateTime={dateStr}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<RoomAvailabilityDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(result);
        Assert.True(result.IsAvailable);
    }

    /// <summary>
    /// 2.2. Проверить доступность зала: зал занят во время идущей тренировки.
    /// </summary>
    [Fact]
    public async Task CheckRoomAvailability_ShouldReturnFalse_WhenBookingIsInProgressInDatabase()
    {
        var busyBooking = DataSeeder.Bookings[0];
        var busyTime = busyBooking.LessonDateTime.AddMinutes(busyBooking.Duration.TotalMinutes / 2);

        var roomName = Uri.EscapeDataString(busyBooking.RoomName);
        var dateStr = Uri.EscapeDataString(busyTime.ToString("O"));

        var response = await fixture.ApiClient.GetAsync(
            $"/api/Analytics/room-availability?roomName={roomName}&dateTime={dateStr}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<RoomAvailabilityDto>(TestContext.Current.CancellationToken);
        Assert.NotNull(result);
        Assert.False(result.IsAvailable);
    }

    /// <summary>
    /// 3. Вывести информацию о клиентах с просроченным абонементом, упорядочить по ФИО.
    /// </summary>
    [Fact]
    public async Task GetExpiredMemberships_ShouldReturnSortedMembersFromDatabase()
    {
        var expectedIds = new[]
        {
            DataSeeder.Members[6].Id,
            DataSeeder.Members[4].Id,
            DataSeeder.Members[8].Id,
            DataSeeder.Members[2].Id
        };

        var dateStr = Uri.EscapeDataString(_testDate.ToString("O"));
        var response = await fixture.ApiClient.GetAsync(
            $"/api/Analytics/expired-memberships?asOfDate={dateStr}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var actual = await response.Content.ReadFromJsonAsync<List<MemberDto>>(TestContext.Current.CancellationToken);
        Assert.NotNull(actual);
        Assert.Equal(expectedIds, actual.Select(m => m.Id).ToArray());
    }

    /// <summary>
    /// 4. Вывести информацию о занятиях за выбранный месяц в выбранном зале.
    /// </summary>
    [Fact]
    public async Task GetRoomBookings_ShouldReturnBookingsForSelectedMonthAndRoomFromDatabase()
    {
        var expectedIds = new[]
        {
            DataSeeder.Bookings[0].Id,
            DataSeeder.Bookings[2].Id
        };

        var roomName = Uri.EscapeDataString("Зал №1");
        var response = await fixture.ApiClient.GetAsync(
            $"/api/Analytics/room-bookings?roomName={roomName}&year={_testDate.Year}&month={_testDate.Month}",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var actual = await response.Content.ReadFromJsonAsync<List<BookingDto>>(TestContext.Current.CancellationToken);
        Assert.NotNull(actual);
        Assert.Equal(expectedIds.OrderBy(id => id), actual.Select(b => b.Id).OrderBy(id => id));
    }

    /// <summary>
    /// 5. Вывести топ-5 наиболее популярных тренеров по количеству записей в БД.
    /// </summary>
    [Fact]
    public async Task GetTopFiveTrainers_ShouldReturnTopFiveTrainersFromDatabase()
    {
        var expectedIds = new[]
        {
            DataSeeder.Trainers[0].Id,
            DataSeeder.Trainers[2].Id,
            DataSeeder.Trainers[4].Id,
            DataSeeder.Trainers[1].Id,
            DataSeeder.Trainers[3].Id
        };

        var response = await fixture.ApiClient.GetAsync(
            "/api/Analytics/top-trainers",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var actual = await response.Content.ReadFromJsonAsync<List<PopularTrainerDto>>(TestContext.Current.CancellationToken);
        Assert.NotNull(actual);
        Assert.Equal(expectedIds, actual.Select(x => x.Trainer.Id).ToArray());
        Assert.Equal(new[] { 3, 3, 2, 1, 1 }, actual.Select(x => x.BookingsCount));
    }

    /// <summary>
    /// 6. Проверка полного цикла CRUD-операций в БД через REST API.
    /// </summary>
    [Fact]
    public async Task CrudLifecycle_ForSpecialization_ShouldPersistChangesInDatabase()
    {
        var ct = TestContext.Current.CancellationToken;

        var createPayload = new SpecializationCreateUpdateDto("Тестовая специализация Aspire");
        using var postResponse = await fixture.ApiClient.PostAsJsonAsync("/api/Specializations", createPayload, ct);
        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        var created = await postResponse.Content.ReadFromJsonAsync<SpecializationDto>(ct);
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);

        Assert.Equal(createPayload.Name, created.Name);
        var url = $"/api/Specializations/{created.Id}";
        Assert.Equal(created, await fixture.ApiClient.GetFromJsonAsync<SpecializationDto>(url, ct));

        var updatePayload = new SpecializationCreateUpdateDto("Обновленная специализация Aspire");
        using var putResponse = await fixture.ApiClient.PutAsJsonAsync(url, updatePayload, ct);
        Assert.Equal(HttpStatusCode.NoContent, putResponse.StatusCode);
        Assert.Equal(created with { Name = updatePayload.Name },
            await fixture.ApiClient.GetFromJsonAsync<SpecializationDto>(url, ct));

        using var deleteResponse = await fixture.ApiClient.DeleteAsync(url, ct);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var getAfterDelete = await fixture.ApiClient.GetAsync(url, ct);
        Assert.Equal(HttpStatusCode.NotFound, getAfterDelete.StatusCode);
    }
}
