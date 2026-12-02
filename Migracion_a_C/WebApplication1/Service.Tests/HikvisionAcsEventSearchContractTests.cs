using System.Text.Json;
using Models.WebApi;
using Xunit;

namespace Service.Tests;

public class HikvisionAcsEventSearchContractTests
{
    [Fact]
    public void AcsEventCond_AlwaysSendsMajorAndMinor()
    {
        var body = new HikvisionAcsEventSearchRequestDto
        {
            AcsEventCond = new HikvisionAcsEventCondDto
            {
                SearchId = "s",
                MaxResults = 30,
                StartTime = "2026-12-01T00:00:00-03:00",
                EndTime = "2026-12-01T01:00:00-03:00",
                Major = new BackfillPollingOptions().AcsEventMajor,
                Minor = new BackfillPollingOptions().AcsEventMinor
            }
        };

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(body));
        var cond = json.RootElement.GetProperty("AcsEventCond");

        Assert.Equal(5, cond.GetProperty("major").GetInt32());
        Assert.Equal(0, cond.GetProperty("minor").GetInt32());
        Assert.True(cond.GetProperty("isAttendanceInfo").GetBoolean());
    }
}
