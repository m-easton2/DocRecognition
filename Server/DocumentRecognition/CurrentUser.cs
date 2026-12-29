using Microsoft.Extensions.Caching.Memory;
using plugin_SharedRPC.Common.Interfaces;
using Rpc = plugin_SharedRPC.Common.Models.DocRecognition;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    public interface ICurrentUser
    {
        Task<Rpc.UserLookupModel> GetSapUserAsync();
    }

    public class CurrentUser : ICurrentUser
    {
        private readonly IHttpContextAccessor _accessor;
        private readonly IDocRecognitionRPC _connector;
        private readonly IMemoryCache _cache;
        private readonly ILogger<CurrentUser> _logger;

        public CurrentUser(IHttpContextAccessor accessor, IDocRecognitionRPC connector, IMemoryCache cache, ILogger<CurrentUser> logger)
        {
            _accessor = accessor;
            _connector = connector;
            _cache = cache;
            _logger = logger;
        }

        public async Task<Rpc.UserLookupModel> GetSapUserAsync()
        {
            var cacheKey = $"UserCache_{_accessor.HttpContext?.User?.Identity?.Name}";

            if (_cache.TryGetValue(cacheKey, out Rpc.UserLookupModel sapUser))
                return sapUser;

            try
            {
                sapUser = await _connector.GetInternalUsernameAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not get the SAP user for {UserName}", _accessor.HttpContext?.User?.Identity?.Name);
                throw new SapUnavailableException("SAP cannot be reached right now", ex);
            }

            _cache.Set(cacheKey, sapUser, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
                SlidingExpiration = TimeSpan.FromMinutes(10)
            });

            return sapUser;
        }
    }
}
