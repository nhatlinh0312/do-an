using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;

namespace WebApplication1.Services.Caching
{
    /// <summary>
    /// In-memory cache implementation với khả năng tracking keys để hỗ trợ remove by prefix.
    /// </summary>
    public class MemoryCacheService : ICacheService
    {
        private readonly IMemoryCache _cache;
        private readonly ConcurrentDictionary<string, byte> _keys = new();
        private readonly SemaphoreSlim _lock = new(1, 1);

        public MemoryCacheService(IMemoryCache cache)
        {
            _cache = cache;
        }

        /// <summary>
        /// Lấy từ cache hoặc tạo mới nếu chưa có (thread-safe).
        /// </summary>
        public T GetOrCreate<T>(string key, Func<T> factory, TimeSpan? expiration = null)
        {
            if (_cache.TryGetValue(key, out T? cachedValue) && cachedValue != null)
            {
                return cachedValue;
            }

            return _cache.GetOrCreate(key, entry =>
            {
                ConfigureCacheEntry(entry, key, expiration);
                return factory();
            })!;
        }

        /// <summary>
        /// Async version của GetOrCreate.
        /// </summary>
        public async Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null)
        {
            if (_cache.TryGetValue(key, out T? cachedValue) && cachedValue != null)
            {
                return cachedValue;
            }

            return (await _cache.GetOrCreateAsync(key, async entry =>
            {
                ConfigureCacheEntry(entry, key, expiration);
                return await factory();
            }))!;
        }

        public bool TryGetValue<T>(string key, out T value)
        {
            return _cache.TryGetValue(key, out value!);
        }

        /// <summary>
        /// Lưu value vào cache với expiration.
        /// </summary>
        public void Set<T>(string key, T value, TimeSpan? expiration = null)
        {
            var cacheEntryOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = expiration ?? TimeSpan.FromMinutes(30)
            };

            cacheEntryOptions.RegisterPostEvictionCallback((k, v, r, s) =>
            {
                _keys.TryRemove(k.ToString()!, out _);
            });

            _cache.Set(key, value, cacheEntryOptions);
            _keys.TryAdd(key, 0);
        }

        public void Remove(string key)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }

        /// <summary>
        /// Xóa tất cả cache entries có key bắt đầu bằng prefix.
        /// </summary>
        public void RemoveByPrefix(string prefix)
        {
            var keysToRemove = _keys.Keys.Where(k => k.StartsWith(prefix)).ToList();
            foreach (var key in keysToRemove)
            {
                Remove(key);
            }
        }

        public void Clear()
        {
            var allKeys = _keys.Keys.ToList();
            foreach (var key in allKeys)
            {
                Remove(key);
            }
        }

        private void ConfigureCacheEntry(ICacheEntry entry, string key, TimeSpan? expiration)
        {
            entry.AbsoluteExpirationRelativeToNow = expiration ?? TimeSpan.FromMinutes(30);
            entry.RegisterPostEvictionCallback((k, v, r, s) =>
            {
                _keys.TryRemove(k.ToString()!, out _);
            });
            _keys.TryAdd(key, 0);
        }
    }
}
