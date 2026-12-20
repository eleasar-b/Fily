using EByte.Fily.Host.Users;
using Xunit;

namespace EByte.Fily.Host.Tests;

/// <summary>Sizes written as Kubernetes resource quantities.</summary>
public sealed class ByteSizeTests
{
    /// <summary>Plain bytes, 1000-based and 1024-based suffixes and decimals are read.</summary>
    /// <param name="text">The size.</param>
    /// <param name="bytes">The bytes it stands for.</param>
    [Theory]
    [InlineData("1000", 1000)]
    [InlineData("1k", 1000)]
    [InlineData("1Ki", 1024)]
    [InlineData("500G", 500_000_000_000)]
    [InlineData(" 50Gi ", 50L << 30)]
    [InlineData("1.5Ti", 3L << 39)]
    [InlineData("2Pi", 2L << 50)]
    public void ReadsSizes(string text, long bytes)
    {
        Assert.True(ByteSize.TryParse(text, out var parsed));
        Assert.Equal(bytes, parsed);
    }

    /// <summary>Unknown suffixes, negative numbers and sizes past a long are refused.</summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData("50 GB")]
    [InlineData("50gi")]
    [InlineData("1K")]
    [InlineData("-1G")]
    [InlineData("")]
    [InlineData("10000Pi")]
    [InlineData("99999999999999999999999999Pi")]
    public void RefusesOtherText(string text)
    {
        Assert.False(ByteSize.TryParse(text, out _));
    }
}
