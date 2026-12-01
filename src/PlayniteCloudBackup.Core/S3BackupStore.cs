using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace PlayniteCloudBackup.Core
{
    /// S3-compatible store; keys are flat prefix/name paths, path-style when a custom endpoint is set.
    public sealed class S3BackupStore : IBackupStore
    {
        private readonly IAmazonS3 s3;
        private readonly string bucket;
        private readonly string prefix;

        public S3BackupStore(string serviceUrl, string region, string accessKey, string secretKey, string bucket, string prefix)
        {
            var config = new AmazonS3Config
            {
                ServiceURL = string.IsNullOrEmpty(serviceUrl) ? null : serviceUrl.TrimEnd('/'),
                AuthenticationRegion = region,
                ForcePathStyle = !string.IsNullOrEmpty(serviceUrl)
            };
            s3 = new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config);
            this.bucket = bucket;
            this.prefix = (prefix ?? "").Trim('/');
        }

        private string KeyOf(string name)
        {
            return string.IsNullOrEmpty(prefix) ? name : prefix + "/" + name;
        }

        public async Task<IReadOnlyList<CloudBackupEntry>> ListAsync(CancellationToken ct = default)
        {
            var result = new List<CloudBackupEntry>();
            string token = null;
            do
            {
                var request = new ListObjectsV2Request
                {
                    BucketName = bucket,
                    Prefix = string.IsNullOrEmpty(prefix) ? null : prefix + "/"
                };
                if (token != null)
                {
                    request.ContinuationToken = token;
                }

                var response = await s3.ListObjectsV2Async(request, ct);
                foreach (var obj in response.S3Objects)
                {
                    var name = obj.Key.Substring((prefix?.Length ?? 0)).TrimStart('/');
                    if (string.IsNullOrEmpty(name) || name.EndsWith("/"))
                    {
                        continue;
                    }

                    result.Add(new CloudBackupEntry
                    {
                        Name = name,
                        Size = obj.Size,
                        LastModifiedUtc = obj.LastModified.ToUniversalTime()
                    });
                }

                token = response.IsTruncated == true ? response.NextContinuationToken : null;
            }
            while (token != null);

            return result;
        }

        public async Task UploadAsync(string name, string filePath, CancellationToken ct = default)
        {
            await s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket,
                Key = KeyOf(name),
                FilePath = filePath
            }, ct);
        }

        public async Task DownloadAsync(string name, string destinationPath, CancellationToken ct = default)
        {
            var response = await s3.GetObjectAsync(bucket, KeyOf(name), ct);
            using (var src = response.ResponseStream)
            using (var dst = File.Create(destinationPath))
            {
                await src.CopyToAsync(dst, 81920, ct);
            }
        }

        public async Task DeleteAsync(string name, CancellationToken ct = default)
        {
            await s3.DeleteObjectAsync(bucket, KeyOf(name), ct);
        }
    }
}
