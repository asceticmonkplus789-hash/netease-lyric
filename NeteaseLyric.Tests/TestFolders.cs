using System.IO;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

/// <summary>测试用的可写目录：优先系统临时目录，受限环境下退回到测试程序集目录。</summary>
public static class TestFolders
{
    public static string Create()
    {
        var roots = new[]
        {
            Path.GetTempPath(),
            Path.Combine(AppContext.BaseDirectory, "test-tmp"),
        };

        foreach (var root in roots)
        {
            try
            {
                var path = Path.Combine(root, "nl-tests-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                return path;
            }
            catch
            {
                // 换下一个候选目录
            }
        }

        throw new IOException("找不到可写的临时目录（系统临时目录与测试程序集目录都不可写）");
    }

    public static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch
        {
            // 清理失败不影响测试结论
        }
    }
}
