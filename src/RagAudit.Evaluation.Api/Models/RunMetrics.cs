using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Store.Entities.Enums;

namespace RagAudit.Evaluation.Api.Models;

internal sealed record RateMetric(int Passed, int SampleSize)
{
    public double? Value => SampleSize == 0 ? null : (double)Passed / SampleSize;
}

internal sealed record CountMetric(int Count, int SampleSize);
internal sealed record LatencyMetric(double? P95Ms, int SampleSize);

internal sealed record RunMetrics(RateMetric HitAt5, RateMetric SourceInContext, RateMetric FactAccuracy,
    RateMetric Grounding, RateMetric Citations, RateMetric Refusal, CountMetric TechnicalFailures,
    CountMetric AssessmentFailures, LatencyMetric SearchLatency, LatencyMetric GenerationLatency,
    Dictionary<CaseDiagnosis, CountMetric> Diagnoses)
{
    public static RunMetrics Calculate(CaseResponse[] cases)
    {
        var completed = cases.Where(item => item.State != CaseState.Pending).ToArray();
        var answers = cases.Where(item => item.Result is not null).ToArray();
        return new RunMetrics(
            Rate(answers.Select(item => item.Retrieval?.HitAt5)),
            Rate(answers.Select(item => item.Retrieval?.SourceInContext)),
            Rate(answers.SelectMany(item => item.Assessment?.Answer?.Facts ?? []).Select(fact => (bool?)fact.Verdict.Passed)),
            Rate(answers.Select(item => item.Assessment?.Answer?.Grounding?.Passed)),
            Rate(answers.Select(item => item.Assessment?.Answer?.Citations?.Passed)),
            Rate(answers.Select(item => item.Assessment?.Answer?.Refusal?.Passed)),
            new(completed.Count(item => item.State == CaseState.Failed), completed.Length),
            new(answers.Count(item => item.Assessment?.ErrorCode is not null), answers.Count(item => item.Assessment is not null)),
            Percentile(answers.Select(item => item.SearchMs)),
            Percentile(answers.Select(item => item.GenerationMs)),
            Enum.GetValues<CaseDiagnosis>().ToDictionary(diagnosis => diagnosis,
                diagnosis => new CountMetric(completed.Count(item => item.Diagnosis == diagnosis), completed.Length)));
    }

    private static RateMetric Rate(IEnumerable<bool?> values)
    {
        var sample = values.OfType<bool>().ToArray();
        return new RateMetric(sample.Count(value => value), sample.Length);
    }

    private static LatencyMetric Percentile(IEnumerable<double?> values)
    {
        var sample = values.OfType<double>().Where(value => double.IsFinite(value) && value >= 0).Order().ToArray();
        return new LatencyMetric(sample.Length == 0 ? null : sample[(int)Math.Ceiling(0.95 * sample.Length) - 1], sample.Length);
    }
}
