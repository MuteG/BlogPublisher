using System;
using System.Linq;
using System.Threading.Tasks;
using Amazon;
using Amazon.CloudFront;
using Amazon.CloudFront.Model;

namespace BlogPublisher.Domain
{
    public sealed class CloudFrontClient : IDisposable
    {
        private readonly Setting _setting;
        private readonly AmazonCloudFrontClient _client;

        public CloudFrontClient(Setting setting)
        {
            _setting = setting;
            var endpoint = RegionEndpoint.GetBySystemName(_setting.S3Region);
            _client = new AmazonCloudFrontClient(_setting.Credentials, endpoint);
        }

        public Task<CreateInvalidationResponse> InvalidAsync(PublishFileCollection files)
        {
            var items = files.GetInvalidationPath().ToList();
            var paths = new Paths { Items = items, Quantity = items.Count };
            // CallerReference 必须唯一，否则 CloudFront 会视为重复请求
            var batch = new InvalidationBatch(paths, Guid.NewGuid().ToString("N"));
            var request = new CreateInvalidationRequest(_setting.CloudFrontDistributionId, batch);
            return _client.CreateInvalidationAsync(request);
        }

        public void Dispose()
        {
            _client.Dispose();
        }
    }
}
