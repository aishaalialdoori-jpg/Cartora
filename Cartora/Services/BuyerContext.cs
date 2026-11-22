using Cartora.Models;
using Microsoft.AspNetCore.Identity;

namespace Cartora.Services
{
    // Answers "is the person looking at this page an approved business buyer?"
    // (they see wholesale prices). The role is read from the database, so an approval
    // by the store works straight away without the customer logging in again.
    public class BuyerContext
    {
        private readonly IHttpContextAccessor _http;
        private readonly UserManager<ApplicationUser> _users;
        private bool? _wholesale;

        public BuyerContext(IHttpContextAccessor http, UserManager<ApplicationUser> users)
        {
            _http = http;
            _users = users;
        }

        public async Task<bool> IsWholesaleAsync()
        {
            if (_wholesale.HasValue) return _wholesale.Value;

            var principal = _http.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true)
            {
                _wholesale = false;
                return false;
            }

            var user = await _users.GetUserAsync(principal);
            _wholesale = user != null
                && user.AccountType == "BusinessBuyer"
                && await _users.IsInRoleAsync(user, "BusinessBuyer");
            return _wholesale.Value;
        }

        // Approved seller? (can list products)
        public async Task<ApplicationUser?> GetApprovedSellerAsync()
        {
            var principal = _http.HttpContext?.User;
            if (principal?.Identity?.IsAuthenticated != true) return null;

            var user = await _users.GetUserAsync(principal);
            if (user == null) return null;

            return user.AccountType == "Seller" && await _users.IsInRoleAsync(user, "Seller") ? user : null;
        }
    }
}
