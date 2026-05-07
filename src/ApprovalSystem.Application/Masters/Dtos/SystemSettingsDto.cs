namespace ApprovalSystem.Application.Masters.Dtos;

public record SystemSettingsDto(
    decimal MonthlyGrantDays,
    decimal MaxCarryoverDays,
    int WorkMinutesPerDay,
    int FiscalYearStartMonth);
