using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace BlogPublisher.Domain;

public class PublishFileCollection : IEnumerable<string>
{
    /// <summary>
    /// CloudFront 的默认配额为每秒 150 个失效路径
    /// </summary>
    private const int MaxInvalidationPaths = 150;

    /// <summary>
    /// RFC 1738 定义的不安全字符，在失效路径中必须进行 URL 编码
    /// </summary>
    private const string UnsafeCharacters = " \"<>#%{}|\\^[]`";

    private readonly List<string> _files = new();
    private readonly List<string> _removedPaths = new();

    public PublishFileCollection(string publishFolder)
    {
        PublishFolder = publishFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, '\\', '/');
    }

    public int Count => _files.Count;

    /// <summary>
    /// 需要从 S3 删除的文件，相对于博客文件夹的路径，以 / 开头
    /// </summary>
    public IReadOnlyList<string> RemovedPaths => _removedPaths;

    public bool HasChanges => _files.Count > 0 || _removedPaths.Count > 0;

    public string PublishFolder { get; }

    public void Add(string file)
    {
        _files.Add(file);
    }

    public void AddRemoved(string relativePath)
    {
        _removedPaths.Add("/" + relativePath.Replace('\\', '/'));
    }

    /// <summary>
    /// 取得相对于发布文件夹的路径，用于显示
    /// </summary>
    public IReadOnlyList<string> GetRelativePaths()
    {
        return _files
            .Select(GetRelativePath)
            .OrderBy(f => f)
            .ToList();
    }

    public IReadOnlyList<string> GetInvalidationPath()
    {
        var setting = Setting.GetInstance();
        if (setting.PublishChangedFileOnly)
        {
            var paths = GetRelativePaths().Concat(_removedPaths).ToList();
            // CloudFront 的失效路径不支持 ~，此时与超出配额时一样，改为失效全部文件
            if (paths.Count <= MaxInvalidationPaths && !paths.Any(p => p.Contains('~')))
            {
                return paths.Select(EncodePath).ToList();
            }
        }
        
        // HACK 考虑经济性的话，固定返回 /* 或许更好 https://docs.aws.amazon.com/zh_cn/AmazonCloudFront/latest/DeveloperGuide/PayingForInvalidation.html
        return new List<string> { "/*" };
    }

    private string GetRelativePath(string path)
    {
        var rel = path.Substring(PublishFolder.Length).Replace('\\', '/');
        if (!rel.StartsWith("/"))
        {
            rel = "/" + rel;
        }
        return rel;
    }

    /// <summary>
    /// 只编码非 ASCII 字符与不安全字符，编码其他字符会导致 CloudFront 失效不到对应的文件
    /// </summary>
    private static string EncodePath(string path)
    {
        var encoded = new StringBuilder();
        foreach (var data in Encoding.UTF8.GetBytes(path))
        {
            if (data <= 0x20 || data >= 0x7F || UnsafeCharacters.Contains((char)data))
            {
                encoded.Append('%').Append(data.ToString("X2"));
            }
            else
            {
                encoded.Append((char)data);
            }
        }

        return encoded.ToString();
    }

    public IEnumerator<string> GetEnumerator()
    {
        return _files.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
