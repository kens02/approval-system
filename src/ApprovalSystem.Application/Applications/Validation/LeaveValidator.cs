using ApprovalSystem.Application.Applications.Errors;
using ApprovalSystem.Domain.Enums;

namespace ApprovalSystem.Application.Applications.Validation;

public static class LeaveValidator
{
    // 検証に成功した場合は (totalMinutes, totalDays) を返す。失敗時は ApplicationServiceException
    public static (int totalMinutes, decimal totalDays) ValidateAndCalculate(
        TakeUnit takeUnit,
        DateOnly dateFrom,
        DateOnly dateTo,
        TimeOnly? timeFrom,
        TimeOnly? timeTo,
        int workMinutesPerDay)
    {
        if (workMinutesPerDay <= 0)
        {
            throw ApplicationServiceException.Validation(
                "INVALID_WORK_MINUTES", "work_minutes_per_day must be positive.");
        }
        if (dateFrom > dateTo)
        {
            throw ApplicationServiceException.Validation(
                "DATE_FROM_AFTER_DATE_TO", "Date from must be on or before date to.");
        }

        if (takeUnit == TakeUnit.Hour)
        {
            if (dateFrom != dateTo)
            {
                throw ApplicationServiceException.Validation(
                    "HOUR_UNIT_REQUIRES_SAME_DAY", "Hour-based leave must start and end on the same day.");
            }
            if (timeFrom is null || timeTo is null)
            {
                throw ApplicationServiceException.Validation(
                    "TIME_REQUIRED", "Time from and time to are required for hour-based leave.");
            }
            if (timeFrom >= timeTo)
            {
                throw ApplicationServiceException.Validation(
                    "TIME_FROM_NOT_BEFORE_TIME_TO", "Time from must be earlier than time to.");
            }
            if (timeFrom.Value.Minute % 15 != 0 || timeTo.Value.Minute % 15 != 0)
            {
                throw ApplicationServiceException.Validation(
                    "TIME_NOT_ON_QUARTER", "Time must be on 15-minute boundaries.");
            }
            if (timeFrom.Value.Second != 0 || timeTo.Value.Second != 0)
            {
                throw ApplicationServiceException.Validation(
                    "TIME_HAS_SECONDS", "Seconds component is not allowed.");
            }

            var minutes = (int)(timeTo.Value - timeFrom.Value).TotalMinutes;
            return (minutes, Math.Round((decimal)minutes / workMinutesPerDay, 2));
        }

        // Day unit
        var days = (dateTo.DayNumber - dateFrom.DayNumber) + 1;
        if (days < 1) days = 1;
        var totalMinutes = days * workMinutesPerDay;
        return (totalMinutes, days);
    }
}
