namespace Dicom.Core.Tests;

[Trait("Requirement", "REQ-007")]
public class PseudonymizerTests
{
    private readonly Pseudonymizer _pseudonymizer = new(TestData.Salt);

    [Fact]
    public void SameIdAndSalt_GiveSamePseudonym()
    {
        var other = new Pseudonymizer(TestData.Salt);

        Assert.Equal(_pseudonymizer.CreatePseudonym("TEST-0001"), other.CreatePseudonym("TEST-0001"));
    }

    [Fact]
    public void DifferentSalt_GivesDifferentPseudonym()
    {
        var other = new Pseudonymizer(TestData.Salt + "-changed");

        Assert.NotEqual(_pseudonymizer.CreatePseudonym("TEST-0001"), other.CreatePseudonym("TEST-0001"));
    }

    [Fact]
    public void DifferentIds_GiveDifferentPseudonyms()
    {
        string[] ids = ["TEST-0001", "TEST-0002", "TEST-0003", "TEST-0004", "TEST-0005"];

        Assert.Equal(ids.Length, ids.Select(_pseudonymizer.CreatePseudonym).Distinct().Count());
    }

    [Fact]
    public void PaddingSpaces_DoNotChangeThePseudonym() =>
        Assert.Equal(_pseudonymizer.CreatePseudonym("TEST-0001"), _pseudonymizer.CreatePseudonym("TEST-0001 "));

    [Fact]
    public void Pseudonym_IsHmacSha256()
    {
        // Calculated independently with Python: hmac.new(salt, b"TEST-0001", sha256).hexdigest()
        const string expected = "f928d12e5128dda2acfc5bc7e0af855e09681dadce80e7edbac55be0d18af751";

        Assert.Equal(expected, _pseudonymizer.CreatePseudonym("TEST-0001"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("                                        ")]
    [InlineData("too-short")]
    [InlineData("<generated-by-setup-script>")] // The placeholder from .env.example
    public void MissingOrShortSalt_IsRefused(string? salt)
    {
        var exception = Assert.Throws<ArgumentException>(() => new Pseudonymizer(salt));

        if (!string.IsNullOrWhiteSpace(salt))
        {
            Assert.DoesNotContain(salt, exception.Message);
        }
    }
}
