using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using BlogPublisher.Domain;
using BlogPublisher.View;
using NLog;

namespace BlogPublisher.ViewModel
{
    public class MainModel
    {
        private readonly Publisher _publisher = new Publisher();
        private readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly Setting _setting = Setting.GetInstance();

        public Setting Setting => _setting;

        public void Initialize()
        {
            InitLog();
        }

        public async Task SelectAccessKeyAsync(Window parent)
        {
            var topLevel = TopLevel.GetTopLevel(parent);
            if (topLevel == null) return;

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择密钥文件",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("密钥文件 (*.csv)")
                    {
                        Patterns = new[] { "*.csv" }
                    },
                    new FilePickerFileType("所有文件 (*.*)")
                    {
                        Patterns = new[] { "*.*" }
                    }
                }
            });

            if (files.Count > 0)
            {
                var path = files[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(path))
                {
                    _setting.AccessKeyFile = path;
                }
            }
        }

        public async Task SelectLocalBlogDirectoryAsync(Window parent)
        {
            var topLevel = TopLevel.GetTopLevel(parent);
            if (topLevel == null) return;

            var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "选择本地博客文件夹",
                AllowMultiple = false
            });

            if (folders.Count > 0)
            {
                var path = folders[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(path))
                {
                    _setting.LocalBlogDirectory = path;
                }
            }
        }

        public async Task<bool> PublishAsync(Window parent)
        {
            try
            {
                _setting.Save();
                // 计算哈希与复制文件比较耗时，放到后台线程以免界面失去响应
                var files = await Task.Run(() => _publisher.Judge());
                if (!files.HasChanges)
                {
                    await MessageBoxWindow.ShowAsync(parent, "没有发现需要发布的文件！", "提示");
                    return false;
                }

                // 删除无法撤销，因此有文件要删除时总是先确认
                if (_setting.PreviewBeforePublish || files.RemovedPaths.Count > 0)
                {
                    var preview = new PublishPreviewWindow
                    {
                        DataContext = new PublishPreviewModel
                        {
                            PublishPaths = GetPreviewText(files)
                        }
                    };
                    var result = await preview.ShowDialog<bool?>(parent);
                    if (result != true)
                    {
                        return false;
                    }
                }

                await Task.Run(() => _publisher.PublishAsync(files));

                await MessageBoxWindow.ShowAsync(parent, "发布完毕。", "成功");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex);
                await MessageBoxWindow.ShowAsync(parent, $"发布失败：{ex.Message}{Environment.NewLine}详细信息请查看日志文件。", "失败");
                return false;
            }
        }

        private static string GetPreviewText(PublishFileCollection files)
        {
            var lines = new List<string>();
            if (files.RemovedPaths.Count > 0)
            {
                lines.Add($"将从 S3 删除 {files.RemovedPaths.Count} 个文件（无法撤销）：");
                lines.AddRange(files.RemovedPaths);
                lines.Add(string.Empty);
            }

            if (files.Count > 0)
            {
                lines.Add($"将上传 {files.Count} 个文件：");
                lines.AddRange(files.GetRelativePaths());
            }

            return string.Join(Environment.NewLine, lines);
        }

        private void InitLog()
        {
            var config = new NLog.Config.LoggingConfiguration();

            // Targets where to log to: File and Console
            // 使用程序所在文件夹而不是当前工作目录，日期由 NLog 在写入时计算
            var logfile = new NLog.Targets.FileTarget("logfile")
            {
                FileName = "${basedir}/Log/${date:format=yyyyMMdd}.log"
            };
            
            // Rules for mapping loggers to targets            
            config.AddRule(LogLevel.Debug, LogLevel.Fatal, logfile);
            
            // Apply config           
            LogManager.Configuration = config;
        }
    }
}
