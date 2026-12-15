using Microsoft.Copilot.Rpc;
using PowerPilot.Agents;
using PowerPilot.Core.Models;

namespace PowerPilot.Tests;

#pragma warning disable MCPSDK001
public class ApplianceDecisionServiceTests
{
    [Theory]
    [InlineData(1.79, 0)]
    [InlineData(1.8, 1)]
    [InlineData(2.0, 2)]
    [InlineData(7.4, 4)]
    public void CandidatesMustFitSurplus(double surplus, int expectedCount)
    {
        Assert.Equal(expectedCount, ApplianceDecisionService.GetCandidates((decimal)surplus).Length);
    }

    [Fact]
    public void ChoiceProducesConditionalSuggestion()
    {
        var result = Result("dishwasher");
        var suggestion = ApplianceDecisionService.Interpret(result, ApplianceDecisionService.GetCandidates(2m));
        Assert.Equal(1.8m, suggestion.EstimatedPowerKw);
        Assert.Contains("if available", suggestion.Message);
        Assert.Contains("dishwasher", suggestion.Message);
    }

    [Fact]
    public void TiedOrNoneChoiceDoesNotSuggestAnAppliance()
    {
        var candidates = ApplianceDecisionService.GetCandidates(2m);
        Assert.Null(ApplianceDecisionService.Interpret(Result("dishwasher", tied: true), candidates).EstimatedPowerKw);
        Assert.Null(ApplianceDecisionService.Interpret(Result("none"), candidates).EstimatedPowerKw);
    }

    [Fact]
    public void RejectsUnknownOrRefusedAnswers()
    {
        var candidates = ApplianceDecisionService.GetCandidates(2m);
        Assert.Throws<InvalidOperationException>(() => ApplianceDecisionService.Interpret(Result("dryer"), candidates));
        var refusal = new DecisionsAskResult { Answers = [new DecisionAnswerRefused { Name = "appliance" }] };
        Assert.Throws<InvalidOperationException>(() => ApplianceDecisionService.Interpret(refusal, candidates));
    }

    [Fact]
    public void RecommendationRequiresFreshAndSufficientSurplus()
    {
        var now = DateTime.UtcNow;
        var reading = new P1Telegram { Timestamp = now, CurrentPowerDelivery = 2m };
        Assert.True(EnergyMonitoringAgentService.IsUsableReading(reading, now, 2m));
        Assert.False(EnergyMonitoringAgentService.IsUsableReading(reading, now, 2.1m));
        Assert.False(EnergyMonitoringAgentService.IsUsableReading(reading, now.AddMinutes(3), 2m));
        Assert.False(EnergyMonitoringAgentService.IsUsableReading(null, now, 2m));
    }

    private static DecisionsAskResult Result(string value, bool tied = false) => new()
    {
        Answers =
        [
            new DecisionAnswerChoice
            {
                Name = "appliance",
                Value = value,
                Tied = tied,
                Confidence = 1,
                Probabilities = []
            }
        ]
    };
}
#pragma warning restore MCPSDK001
