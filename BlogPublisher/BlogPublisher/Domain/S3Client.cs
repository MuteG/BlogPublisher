using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Amazon;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;

namespace BlogPublisher.Domain
{
    public sealed class S3Client : IDisposable
    {
        /// <summary>
        /// DeleteObjects 单次请求的对象数上限
        /// </summary>
        private const int MaxDeleteObjects = 1000;

        private readonly Setting _setting;
        private readonly AmazonS3Client _client;

        public S3Client(Setting setting)
        {
            _setting = setting;
            var endpoint = RegionEndpoint.GetBySystemName(_setting.S3Region);
            _client = new AmazonS3Client(_setting.Credentials, endpoint);
        }

        public async Task UploadAsync()
        {
            using var directoryTransferUtility = new TransferUtility(_client);
            await directoryTransferUtility.UploadDirectoryAsync(
                _setting.PublishDirectory,
                _setting.S3BucketName,
                "*.*", SearchOption.AllDirectories);
        }

        /// <summary>
        /// 删除指定的对象，有任何一个删除失败时抛出 <see cref="IOException"/>
        /// </summary>
        public async Task DeleteAsync(IEnumerable<string> paths)
        {
            foreach (var chunk in paths.Chunk(MaxDeleteObjects))
            {
                try
                {
                    await _client.DeleteObjectsAsync(new DeleteObjectsRequest
                    {
                        BucketName = _setting.S3BucketName,
                        Objects = chunk.Select(p => new KeyVersion { Key = p.TrimStart('/') }).ToList(),
                        Quiet = true
                    });
                }
                catch (DeleteObjectsException ex) when (ex.Response?.DeleteErrors?.Count > 0)
                {
                    // SDK 的异常信息只有失败件数，补充具体原因
                    var error = ex.Response.DeleteErrors[0];
                    throw new IOException($"删除 S3 文件 {error.Key} 时失败（{error.Code}）：{error.Message}", ex);
                }
            }
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
