using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Services.ServiceHelpers
{

    public class CacheStore<T> where T : class
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
        private readonly IMemoryCache _cache;
        private readonly string _prefix;

        public CacheStore(IMemoryCache cache, string prefix)
        {
            _cache = cache;
            _prefix = prefix;
        }

        // Stores the item under a new id and returns that id
        public Guid Add(T value)
        {
            Guid id = Guid.NewGuid();
            _cache.Set($"{_prefix}:{id}", value, Lifetime);
            return id;
        }

        // Returns the item, or null if it is missing or expired
        public T? Get(Guid id)
        {

            return _cache.TryGetValue($"{_prefix}:{id}", out T? value) ? value : null;
        }

        public (T? Item, TError error) GetOrError<TError>(Guid Id, TError notFound) where TError : struct, Enum
        {
            T? item = Get(Id);
            if (item is null)
            {
                return (null, notFound);
            }
            return (item, default);
        }
    }
}
