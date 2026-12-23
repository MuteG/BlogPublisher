using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BlogPublisher.Domain;

public class PublishFileJudge
{
    private const int HashLength = 32;

    private readonly Dictionary<string, string> _dict;

    public PublishFileJudge()
    {
        _dict = LoadPublishFileHashDictionary();
    }

    public PublishFileCollection GetPublishFiles()
    {
        var setting = Setting.GetInstance();
        ResetPublishFolder(setting);
        var files = new PublishFileCollection(setting.PublishDirectory);
        var localFiles = Directory.GetFiles(setting.LocalBlogDirectory, "*.*", SearchOption.AllDirectories);
        if (localFiles.Length == 0)
        {
            // 避免 hugo 尚未生成或选错文件夹时，把已发布的文件全部判定为无用文件
            throw new InvalidOperationException("本地博客文件夹中没有任何文件，请确认博客是否已生成。");
        }

        foreach (var file in localFiles)
        {
            if (_dict.ContainsKey(file))
            {
                var fileHash = GetHash(file);
                if (string.CompareOrdinal(_dict[file], fileHash) != 0 ||
                    !setting.PublishChangedFileOnly)
                {
                    _dict[file] = fileHash;
                    var publishFile = MoveToPublishDirectory(file);
                    files.Add(publishFile);
                }
            }
            else
            {
                _dict.Add(file, GetHash(file));
                var publishFile = MoveToPublishDirectory(file);
                files.Add(publishFile);
            }
        }

        if (setting.DeleteRemovedFiles)
        {
            CollectRemovedFiles(setting, localFiles, files);
        }

        return files;
    }

    /// <summary>
    /// 找出曾经发布过、但本地已经不存在的文件。
    /// 只以发布记录为准，不会涉及存储桶中由其他途径上传的文件
    /// </summary>
    private void CollectRemovedFiles(Setting setting, IEnumerable<string> localFiles, PublishFileCollection files)
    {
        // S3 的键区分大小写，因此按区分大小写比较
        var localPaths = localFiles
            .Select(f => Path.GetRelativePath(setting.LocalBlogDirectory, f))
            .ToHashSet(StringComparer.Ordinal);
        foreach (var file in _dict.Keys.ToList())
        {
            var relativePath = Path.GetRelativePath(setting.LocalBlogDirectory, file);
            // 忽略其他博客文件夹的发布记录
            if (Path.IsPathRooted(relativePath) ||
                relativePath.Split(Path.DirectorySeparatorChar)[0] == "..")
            {
                continue;
            }

            if (!localPaths.Contains(relativePath))
            {
                files.AddRemoved(relativePath);
                _dict.Remove(file);
            }
        }
    }

    /// <summary>
    /// 记录本次发布文件的哈希值，应在发布成功之后调用
    /// </summary>
    public void SaveHashes()
    {
        SavePublishFileHashDictionary(_dict);
    }

    private Dictionary<string, string> LoadPublishFileHashDictionary()
    {
        var dict = new Dictionary<string, string>();
        var setting = Setting.GetInstance();
        if (File.Exists(setting.PublishFileHashDictionary))
        {
            var lines = File.ReadAllLines(setting.PublishFileHashDictionary);
            foreach (var line in lines)
            {
                // 文件路径中可能含有逗号，以最后一个逗号作为分隔
                var index = line.LastIndexOf(',');
                // 旧版本会把含有逗号的路径截断，忽略这种无效的记录
                if (index > 0 && line.Length - index - 1 == HashLength)
                {
                    dict[line.Substring(0, index)] = line.Substring(index + 1);
                }
            }
        }
            
        return dict;
    }

    private void ResetPublishFolder(Setting setting)
    {
        if (Directory.Exists(setting.PublishDirectory))
        {
            Directory.Delete(setting.PublishDirectory, true);
        }

        Directory.CreateDirectory(setting.PublishDirectory);
    }

    private string GetHash(string file)
    {
        using var md5 = MD5.Create();
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read);
        var hash = new StringBuilder();
        foreach (var data in md5.ComputeHash(stream))
        {
            hash.Append(data.ToString("X2"));
        }
            
        return hash.ToString();
    }

    private string MoveToPublishDirectory(string file)
    {
        var setting = Setting.GetInstance();
        var relativePath = Path.GetRelativePath(setting.LocalBlogDirectory, file);
        var publishFile = Path.Combine(setting.PublishDirectory, relativePath);
        var publishFolder = Path.GetDirectoryName(publishFile);
        if (publishFolder != null && !Directory.Exists(publishFolder))
        {
            Directory.CreateDirectory(publishFolder);
        }
            
        File.Copy(file, publishFile, true);
        return publishFile;
    }

    private void SavePublishFileHashDictionary(Dictionary<string, string> dict)
    {
        var setting = Setting.GetInstance();
        var folder = Path.GetDirectoryName(setting.PublishFileHashDictionary);
        if (folder != null && !Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllLines(setting.PublishFileHashDictionary,
            dict.Select(kv => $"{kv.Key},{kv.Value}"),
            Encoding.UTF8);
    }
}
