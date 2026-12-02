namespace Starling.Tests;

public sealed class SelectionRequestTests
{
    [Fact]
    public void Request_uses_candidate_scope_as_the_default_selection_key()
    {
        var request = new SelectionRequest<string, string>("profile", "context", new CandidateSet<string>("team:42", []));

        Assert.Equal("team:42", request.SelectionKey);
    }

    [Fact]
    public void Request_preserves_an_explicit_selection_key()
    {
        var request = new SelectionRequest<string, string>("profile", "context", new CandidateSet<string>("team:42", []), "ticket:100");

        Assert.Equal("ticket:100", request.SelectionKey);
    }

    [Fact]
    public void Request_rejects_a_blank_explicit_selection_key()
    {
        Assert.Throws<ArgumentException>(() => new SelectionRequest<string, string>("profile", "context", new CandidateSet<string>("team:42", []), " "));
    }
}
