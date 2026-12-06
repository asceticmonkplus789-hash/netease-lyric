using System.Text.RegularExpressions;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public partial class WeapiCryptoTests
{
    [GeneratedRegex("^[0-9a-f]{256}$")]
    private static partial Regex SecKeyPattern();

    [Fact]
    public void 输出包含_params_与_encSecKey()
    {
        var result = WeapiCrypto.Encrypt(new { id = "123", lv = -1 });

        Assert.True(result.ContainsKey("params"));
        Assert.True(result.ContainsKey("encSecKey"));
        Assert.False(string.IsNullOrWhiteSpace(result["params"]));
    }

    [Fact]
    public void encSecKey_是256位小写十六进制()
    {
        var result = WeapiCrypto.Encrypt(new { id = "1" });

        Assert.Matches(SecKeyPattern(), result["encSecKey"]);
    }

    [Fact]
    public void params_是_16字节对齐的_Base64()
    {
        var result = WeapiCrypto.Encrypt(new { id = "1", name = "中文歌词" });
        var bytes = Convert.FromBase64String(result["params"]);

        Assert.NotEmpty(bytes);
        Assert.Equal(0, bytes.Length % 16);
    }

    [Fact]
    public void 每次加密使用不同随机密钥()
    {
        var first = WeapiCrypto.Encrypt(new { id = "1" });
        var second = WeapiCrypto.Encrypt(new { id = "1" });

        Assert.NotEqual(first["params"], second["params"]);
        Assert.NotEqual(first["encSecKey"], second["encSecKey"]);
    }

    [Fact]
    public void 中文与嵌套对象可以序列化加密()
    {
        var result = WeapiCrypto.Encrypt(new
        {
            ids = "[1,2,3]",
            lv = -1,
            tv = -1,
            extra = new { note = "测试" },
        });

        Assert.NotEmpty(result["params"]);
        Assert.Matches(SecKeyPattern(), result["encSecKey"]);
    }
}
