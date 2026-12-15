using System.Globalization;
using Microsoft.Copilot;
using Microsoft.Copilot.Rpc;
using PowerPilot.Core.Models;

namespace PowerPilot.Agents;

#pragma warning disable MCPSDK001 // Decision models are a public preview API.
internal sealed class ApplianceDecisionService
{
    private static readonly Appliance[] Appliances =
    [
        new("dishwasher", "dishwasher", 1.8m),
        new("washing-machine", "washing machine", 2.0m),
        new("dryer", "dryer", 3.0m),
        new("ev-charger", "EV charger", 7.4m)
    ];

    private readonly CopilotClient _client;

    public ApplianceDecisionService(CopilotClient client) => _client = client;

    public async Task<ApplianceSuggestion> SuggestAsync(P1Telegram telegram, CancellationToken cancellationToken)
    {
        var candidates = GetCandidates(telegram.NetPower);
        if (candidates.Length == 0)
            return new("No example appliance fits the current surplus; appliance power use varies.", null);

        await _client.StartAsync(cancellationToken);

        var choices = candidates.Select(a => new DecisionOption
        {
            Value = a.Id,
            Description = $"{a.Name}, approximately {a.PowerKw.ToString(CultureInfo.InvariantCulture)} kW"
        }).ToList();
        choices.Add(new DecisionOption
        {
            Value = "none",
            Description = "None of the listed appliances is a suitable choice"
        });
        var result = await _client.Rpc.Decisions.AskAsync(
            new DecisionContextText
            {
                Text = $"Current measured grid export: {telegram.NetPower.ToString(CultureInfo.InvariantCulture)} kW. " +
                       "The appliances listed are found in our house; I've provided their actual consumption. " +
                       "Power is an estimate, and solar surplus can change."
            },
            [new DecisionQuestionChoice
            {
                Name = "appliance",
                Instructions = "Which example appliance is the best fit for using the current surplus, if available? Choose none if no listed appliance is suitable.",
                Options = choices
            }],
            timeoutMs: 10000,
            cancellationToken: cancellationToken);

        return Interpret(result, candidates);
    }

    internal static Appliance[] GetCandidates(decimal surplusKw) =>
        Appliances.Where(a => a.PowerKw <= surplusKw).ToArray();

    internal static ApplianceSuggestion Interpret(DecisionsAskResult result, Appliance[] candidates)
    {
        if (result.Answers.Count != 1 || result.Answers[0] is not DecisionAnswerChoice answer ||
            answer.Name != "appliance")
            throw new InvalidOperationException("Decision model did not return an appliance choice.");
        if (answer.Tied)
            return new("The decision model could not choose between appliances.", null);
        if (answer.Value == "none")
            return new("The decision model did not identify a suitable example appliance.", null);

        var selected = candidates.SingleOrDefault(a => a.Id == answer.Value)
            ?? throw new InvalidOperationException("Decision model returned an unknown appliance.");
        return new($"Decision model suggestion: consider starting the {selected.Name}, if available " +
                   $"(estimated {selected.PowerKw.ToString("0.0", CultureInfo.InvariantCulture)} kW; actual power and solar surplus vary).",
                   selected.PowerKw);
    }

    internal sealed record Appliance(string Id, string Name, decimal PowerKw);
}
internal sealed record ApplianceSuggestion(string Message, decimal? EstimatedPowerKw);
#pragma warning restore GHCP001
