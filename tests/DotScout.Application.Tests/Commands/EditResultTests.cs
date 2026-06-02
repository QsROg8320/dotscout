using DotScout.Domain.Entities;

namespace DotScout.Application.Tests.Commands;

public class EditResultTests
{
    [Test]
    public async Task EditResult_Ambiguous_HasCandidates()
    {
        var candidates = new List<(string Sig, int Start, int End)>
        {
            ("void Foo()", 10, 15),
            ("void Foo(int x)", 20, 25)
        };
        var result = EditResult.Ambiguous(candidates);

        await Assert.That(result.Candidates).IsNotNull();
        await Assert.That(result.Candidates!.Count).IsEqualTo(2);
    }

    [Test]
    public async Task EditResult_Ambiguous_CandidatesHaveCorrectData()
    {
        var candidates = new List<(string Sig, int Start, int End)>
        {
            ("void Foo()", 10, 15)
        };
        var result = EditResult.Ambiguous(candidates);

        var candidate = result.Candidates![0];
        await Assert.That(candidate.Signature).IsEqualTo("void Foo()");
        await Assert.That(candidate.StartLine).IsEqualTo(10);
        await Assert.That(candidate.EndLine).IsEqualTo(15);
    }

    [Test]
    public async Task EditResult_Ambiguous_EditAppliedIsFalse()
    {
        var candidates = new List<(string Sig, int Start, int End)>
        {
            ("void Foo()", 10, 15)
        };
        var result = EditResult.Ambiguous(candidates);

        await Assert.That(result.EditApplied).IsFalse();
    }

    [Test]
    public async Task EditResult_Failure_NoCandidates()
    {
        var result = EditResult.Failure("Symbol not found");

        await Assert.That(result.Candidates).IsNull();
        await Assert.That(result.EditApplied).IsFalse();
    }

    [Test]
    public async Task EditResult_Ambiguous_HasAmbiguousSymbolError()
    {
        var candidates = new List<(string Sig, int Start, int End)>
        {
            ("void Foo()", 10, 15)
        };
        var result = EditResult.Ambiguous(candidates);

        await Assert.That(result.CompileErrors.Count).IsGreaterThan(0);
        await Assert.That(result.CompileErrors[0].Code).IsEqualTo("AMBIGUOUS_SYMBOL");
    }
}
