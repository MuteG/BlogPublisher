using System.Threading.Tasks;

namespace BlogPublisher.Domain
{
    public class Publisher
    {
        private PublishFileJudge _judge;

        public PublishFileCollection Judge()
        {
            Setting.GetInstance().Validate();
            _judge = new PublishFileJudge();
            return _judge.GetPublishFiles();
        }

        /// <summary>
        /// 发布由 <see cref="Judge"/> 得到的文件
        /// </summary>
        public async Task PublishAsync(PublishFileCollection files)
        {
            if (files.HasChanges)
            {
                var setting = Setting.GetInstance();
                using var s3 = new S3Client(setting);
                using var cloudFront = new CloudFrontClient(setting);
                if (files.Count > 0)
                {
                    await s3.UploadAsync();
                }

                // 先上传再删除，避免上传失败时线上缺少文件
                await s3.DeleteAsync(files.RemovedPaths);
                await cloudFront.InvalidAsync(files);

                // 全部成功之后才记录哈希值，否则取消或失败的文件下次会被误判为未变更
                _judge.SaveHashes();
            }
        }
    }
}
