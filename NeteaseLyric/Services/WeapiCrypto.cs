using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace NeteaseLyric.Services;

/// <summary>
/// 网易云 weapi 加密：两轮 AES-128-CBC（固定 IV）+ 裸 RSA（无填充），与官方网页端一致。
/// 说明：这是客户端/网页自己在用的公开算法，仅用于拉取当前播放歌曲的歌词。
/// </summary>
public static class WeapiCrypto
{
    private const string Iv = "0102030405060708";
    private const string PresetKey = "0CoJUm6Qyw8W8jud";
    private const string KeyChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private const int KeyLength = 16;

    private const string ModulusHex =
        "00e0b509f6259df8642dbc35662901477df22677ec152b5ff68ace615bb7b725152b3ab17a876aea8a5aa76d2e417629ec4ee341f56135fccf695280104e0312ecbda92557c93870114af6c9d05c4f7f0c3685b7a46bee255932575cce10b424d813cfe4875d3e82047b97ddef52741d546b8e289dc6935b3ece0462db0a22b8e7";

    private const int Exponent = 0x010001;

    private static readonly BigInteger Modulus =
        new(Convert.FromHexString(ModulusHex), isUnsigned: true, isBigEndian: true);

    /// <summary>把请求体加密成 weapi 需要的 <c>params</c> / <c>encSecKey</c>。</summary>
    public static Dictionary<string, string> Encrypt(object payload)
    {
        var json = JsonSerializer.Serialize(payload);
        var secretKey = RandomNumberGenerator.GetString(KeyChars, KeyLength);

        // 官方实现：先固定密钥加密一次，再用随机密钥加密一次，两次都取 Base64 文本
        var once = AesEncrypt(json, PresetKey);
        var twice = AesEncrypt(once, secretKey);

        return new Dictionary<string, string>
        {
            ["params"] = twice,
            ["encSecKey"] = RsaEncrypt(secretKey),
        };
    }

    private static string AesEncrypt(string plainText, string key)
    {
        using var aes = Aes.Create();
        aes.Key = Encoding.UTF8.GetBytes(key);
        aes.IV = Encoding.UTF8.GetBytes(Iv);
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var plain = Encoding.UTF8.GetBytes(plainText);
        var cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
        return Convert.ToBase64String(cipher);
    }

    private static string RsaEncrypt(string secretKey)
    {
        // 官方实现是把随机密钥倒序后当成大整数做裸 RSA（无 PKCS#1 填充），结果按十六进制补到 256 位
        var reversed = string.Concat(secretKey.Reverse());
        var message = new BigInteger(Encoding.UTF8.GetBytes(reversed), isUnsigned: true, isBigEndian: true);
        var encrypted = BigInteger.ModPow(message, Exponent, Modulus);

        // 注意：BigInteger.ToString("x") 在最高位为 1 时会补一个前导 0（二补码语义），
        // 于是约一半的密文会变成 257 位。这里改为按字节输出，保证正好 256 位十六进制。
        var bytes = encrypted.ToByteArray(isUnsigned: true, isBigEndian: true);
        if (bytes.Length > 128)
        {
            bytes = bytes[^128..]; // 去掉可能的前导 0x00
        }

        return Convert.ToHexString(bytes).ToLowerInvariant().PadLeft(256, '0');
    }
}
