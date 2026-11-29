using CSweet.Agent.SDK;

namespace CSweet.Agent.Director.VideoGame.Tests;

public sealed class SemanticArtifactReviewTests
{
    private static SemanticArtifactFinding Finding(bool blocking = false, string? followUp = "Add the missing owner.") =>
        new("missing-owner", "Ownership", "Major", blocking, "No accountable owner for the art pipeline.", followUp);

    [Fact]
    public void CompleteReviewIsAcceptedUnchanged()
    {
        var review = new SemanticArtifactReview("changes-required", "One owner is missing.", [Finding(blocking: true)]);
        Assert.Same(review, VideoGameDirectorAgent.NormalizeSemanticReview(review));
        var empty = new SemanticArtifactReview("accepted", "Aligned with the approved scope.", []);
        Assert.Same(empty, VideoGameDirectorAgent.NormalizeSemanticReview(empty));
    }

    [Fact]
    public void UnknownDispositionAndSeverityAreLeftToTheConservativeDerivation()
    {
        var review = new SemanticArtifactReview("looks-good", "Aligned.", [Finding() with { Severity = "Severe" }]);
        Assert.Same(review, VideoGameDirectorAgent.NormalizeSemanticReview(review));
    }

    [Theory]
    [InlineData("", "Aligned.", "disposition is required")]
    [InlineData("accepted", " ", "summary is required")]
    public void MissingTopLevelContentGoesBackToTheModel(string disposition, string summary, string problem)
    {
        var error = Assert.Throws<AgentModelJsonException>(() =>
            VideoGameDirectorAgent.NormalizeSemanticReview(new SemanticArtifactReview(disposition, summary, [])));
        Assert.Contains(problem, error.Problem);
    }

    [Fact]
    public void MissingFindingsArrayGoesBackToTheModel()
    {
        var error = Assert.Throws<AgentModelJsonException>(() =>
            VideoGameDirectorAgent.NormalizeSemanticReview(new SemanticArtifactReview("accepted", "Aligned.", null!)));
        Assert.Contains("findings must be an array", error.Problem);
    }

    [Fact]
    public void IncompleteFindingsAreNamedByPosition()
    {
        var error = Assert.Throws<AgentModelJsonException>(() => VideoGameDirectorAgent.NormalizeSemanticReview(
            new SemanticArtifactReview("changes-required", "Two problems.",
                [Finding(), Finding() with { Code = "" }, Finding(blocking: true, followUp: null)])));
        Assert.DoesNotContain("finding 1", error.Problem);
        Assert.Contains("finding 2 needs a code and a summary", error.Problem);
        Assert.Contains("finding 3 is blocking, so it needs requiredFollowUp", error.Problem);
    }
}
