using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Amazon.Runtime;
using BlogPublisher.Annotations;
using YamlDotNet.Core;
using YamlDotNet.Serialization;

namespace BlogPublisher.Domain
{
    public sealed class Setting : INotifyPropertyChanged
    {
        private static readonly string _configFile;
        private string _accessKeyFile;
        private string _localBlogDirectory;
        private string _s3Region;
        private string _s3BucketName;
        private string _cloudFrontDistributionId;
        private bool _publishChangedFileOnly = true;
        private bool _previewBeforePublish = false;
        private bool _deleteRemovedFiles = true;
        private static Setting _instance;

        static Setting()
        {
            _configFile = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BlogPublisher",
                "app.yml");
        }

        #region 设定项

        /// <summary>
        /// 密钥文件
        /// </summary>
        [YamlMember]
        public string AccessKeyFile
        {
            get => _accessKeyFile;
            set
            {
                if (value == _accessKeyFile) return;
                _accessKeyFile = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// 本地博客文件夹
        /// </summary>
        [YamlMember]
        public string LocalBlogDirectory
        {
            get => _localBlogDirectory;
            set
            {
                if (value == _localBlogDirectory) return;
                _localBlogDirectory = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// S3区域
        /// </summary>
        [YamlMember]
        public string S3Region
        {
            get => _s3Region;
            set
            {
                if (value == _s3Region) return;
                _s3Region = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// S3存储桶名称
        /// </summary>
        [YamlMember]
        public string S3BucketName
        {
            get => _s3BucketName;
            set
            {
                if (value == _s3BucketName) return;
                _s3BucketName = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// CloudFront分配ID
        /// </summary>
        [YamlMember]
        public string CloudFrontDistributionId
        {
            get => _cloudFrontDistributionId;
            set
            {
                if (value == _cloudFrontDistributionId) return;
                _cloudFrontDistributionId = value;
                OnPropertyChanged();
            }
        }

        [YamlIgnore]
        public BasicAWSCredentials Credentials
        {
            get
            {
                if (!File.Exists(AccessKeyFile))
                {
                    throw new FileNotFoundException("没找到访问密钥文件。");
                }

                try
                {
                    var lines = File.ReadAllLines(AccessKeyFile);
                    var headers = lines[0].Split(',').Select(h => h.Trim().ToUpperInvariant()).ToList();
                    var fields = lines[1].Split(',');
                    var accessKeyId = fields[headers.IndexOf("ACCESS KEY ID")].Trim();
                    var secretAccessKey = fields[headers.IndexOf("SECRET ACCESS KEY")].Trim();
                    return new BasicAWSCredentials(accessKeyId, secretAccessKey);
                }
                catch (Exception ex)
                {
                    throw new FileLoadException("访问密钥文件读取失败，请检查文件内容。", ex);
                }
            }
        }

        [YamlIgnore]
        public string PublishDirectory
        {
            get
            {
                return Path.Combine(Path.GetTempPath(), "BlogPublisher", "Publish");
            }
        }

        [YamlIgnore]
        public string PublishFileHashDictionary
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BlogPublisher",
                    "hash.dic");
            }
        }

        [YamlMember]
        public bool PublishChangedFileOnly
        {
            get => _publishChangedFileOnly;
            set
            {
                _publishChangedFileOnly = value;
                OnPropertyChanged();
            }
        }

        [YamlMember]
        public bool PreviewBeforePublish
        {
            get => _previewBeforePublish;
            set 
            {
                _previewBeforePublish = value;
                OnPropertyChanged();
            }   
        }

        /// <summary>
        /// 从 S3 删除本地已经不存在的文件
        /// </summary>
        [YamlMember]
        public bool DeleteRemovedFiles
        {
            get => _deleteRemovedFiles;
            set
            {
                _deleteRemovedFiles = value;
                OnPropertyChanged();
            }
        }

        #endregion

        public event PropertyChangedEventHandler PropertyChanged;
        
        public static Setting GetInstance()
        {
            if (_instance == null)
            {
                _instance = new Setting();
                _instance.DeserializeSetting();
            }
            
            return _instance;
        }

        /// <summary>
        /// 检查发布所需的设定项，不完整时抛出 <see cref="InvalidOperationException"/>
        /// </summary>
        public void Validate()
        {
            if (!File.Exists(AccessKeyFile))
            {
                throw new InvalidOperationException("没找到访问密钥文件，请重新选择。");
            }

            if (!Directory.Exists(LocalBlogDirectory))
            {
                throw new InvalidOperationException("没找到本地博客文件夹，请重新选择。");
            }

            if (string.IsNullOrWhiteSpace(S3Region))
            {
                throw new InvalidOperationException("请填写S3区域。");
            }

            if (string.IsNullOrWhiteSpace(S3BucketName))
            {
                throw new InvalidOperationException("请填写S3存储桶名称。");
            }

            if (string.IsNullOrWhiteSpace(CloudFrontDistributionId))
            {
                throw new InvalidOperationException("请填写CloudFront分配ID。");
            }
        }

        public void Save()
        {
            var folder = Path.GetDirectoryName(_configFile);
            if (folder != null && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            
            SerializeSetting(this, _configFile);
        }

        private void DeserializeSetting()
        {
            Setting setting;
            try
            {
                // 配置文件为空时反序列化结果为 null
                setting = DeserializeSetting<Setting>(_configFile) ?? new Setting();
            }
            catch (YamlException)
            {
                // 配置文件损坏时备份原文件并使用默认设定，避免程序无法启动
                File.Copy(_configFile, _configFile + ".bak", true);
                setting = new Setting();
            }

            AccessKeyFile = setting.AccessKeyFile;
            LocalBlogDirectory = setting.LocalBlogDirectory;
            S3Region = setting.S3Region;
            S3BucketName = setting.S3BucketName;
            CloudFrontDistributionId = setting.CloudFrontDistributionId;
            PublishChangedFileOnly = setting.PublishChangedFileOnly;
            PreviewBeforePublish = setting.PreviewBeforePublish;
            DeleteRemovedFiles = setting.DeleteRemovedFiles;
        }

        private TSetting DeserializeSetting<TSetting>(string settingFile)
            where TSetting : class
        {
            if (File.Exists(settingFile))
            {
                var deserializer = new DeserializerBuilder()
                    .IgnoreUnmatchedProperties()
                    .Build();
                using var stream = new FileStream(settingFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                var setting = deserializer.Deserialize<TSetting>(reader);
                return setting;
            }

            return Activator.CreateInstance<TSetting>();
        }

        private void SerializeSetting(object setting, string settingFile)
        {
            var serializer = new SerializerBuilder()
                .Build();
            using var stream = new FileStream(settingFile, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            serializer.Serialize(writer, setting);
        }

        [NotifyPropertyChangedInvocator]
        private void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
