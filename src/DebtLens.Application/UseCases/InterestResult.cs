namespace DebtLens.Application.UseCases;

public sealed record InterestResult(
    bool InputFound,
    bool NodeFound,
    bool HasChurnData,
    double ChurnInterestPerWeek,
    double SurveyInterestPerWeek,
    double TotalInterestPerWeek,
    double? PaybackWeeks);
