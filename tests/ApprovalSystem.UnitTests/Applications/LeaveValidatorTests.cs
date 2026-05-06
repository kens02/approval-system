using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Application.Applications.Validation;
using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.UnitTests.Applications;

public class LeaveValidatorTests
{
    [Fact]
    public void Hour_SameDay_15MinAligned_ReturnsCorrectMinutes()
    {
        var (m, d) = LeaveValidator.ValidateAndCalculate(
            TakeUnit.Hour,
            new DateOnly(2026, 5, 10),
            new DateOnly(2026, 5, 10),
            new TimeOnly(9, 0),
            new TimeOnly(11, 0),
            workMinutesPerDay: 465);

        Assert.Equal(120, m);
        Assert.Equal(0.26m, d);
    }

    [Fact]
    public void Hour_DifferentDay_Throws()
    {
        var ex = Assert.Throws<ApplicationServiceException>(() => LeaveValidator.ValidateAndCalculate(
            TakeUnit.Hour, new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 11),
            new TimeOnly(9, 0), new TimeOnly(11, 0), 465));
        Assert.Equal("HOUR_UNIT_REQUIRES_SAME_DAY", ex.Code);
    }

    [Fact]
    public void Hour_TimeFromGreaterOrEqual_Throws()
    {
        var ex = Assert.Throws<ApplicationServiceException>(() => LeaveValidator.ValidateAndCalculate(
            TakeUnit.Hour, new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 10),
            new TimeOnly(11, 0), new TimeOnly(9, 0), 465));
        Assert.Equal("TIME_FROM_NOT_BEFORE_TIME_TO", ex.Code);
    }

    [Fact]
    public void Hour_NotOnQuarter_Throws()
    {
        var ex = Assert.Throws<ApplicationServiceException>(() => LeaveValidator.ValidateAndCalculate(
            TakeUnit.Hour, new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 10),
            new TimeOnly(9, 13), new TimeOnly(11, 0), 465));
        Assert.Equal("TIME_NOT_ON_QUARTER", ex.Code);
    }

    [Fact]
    public void Hour_RequiresTimes()
    {
        var ex = Assert.Throws<ApplicationServiceException>(() => LeaveValidator.ValidateAndCalculate(
            TakeUnit.Hour, new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 10),
            null, null, 465));
        Assert.Equal("TIME_REQUIRED", ex.Code);
    }

    [Fact]
    public void Day_RangeCalculatesDaysInclusive()
    {
        var (m, d) = LeaveValidator.ValidateAndCalculate(
            TakeUnit.Day,
            new DateOnly(2026, 5, 10),
            new DateOnly(2026, 5, 12),
            null, null,
            workMinutesPerDay: 465);

        Assert.Equal(465 * 3, m);
        Assert.Equal(3, d);
    }

    [Fact]
    public void DateFromAfterDateTo_Throws()
    {
        var ex = Assert.Throws<ApplicationServiceException>(() => LeaveValidator.ValidateAndCalculate(
            TakeUnit.Day, new DateOnly(2026, 5, 12), new DateOnly(2026, 5, 10),
            null, null, 465));
        Assert.Equal("DATE_FROM_AFTER_DATE_TO", ex.Code);
    }
}
