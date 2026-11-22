(function() {
    var KEY = 'cartora_wishlist_v1';

    function get() {
        try {
            var data = JSON.parse(localStorage.getItem(KEY) || '[]');
            return Array.isArray(data) ? data.filter(function(n) { return Number.isInteger(n) && n > 0; }) : [];
        } catch (e) { return []; }
    }

    function save(ids) {
        try { localStorage.setItem(KEY, JSON.stringify(ids)); } catch (e) { }
        refresh();
    }

    function has(id) { return get().indexOf(id) !== -1; }

    function toggle(id) {
        var ids = get();
        var i = ids.indexOf(id);
        if (i === -1) ids.push(id); else ids.splice(i, 1);
        save(ids);
        return i === -1;
    }

    // Header number and the state of every heart button on the page
    function refresh() {
        var ids = get();
        var badge = document.getElementById('wishCount');
        if (badge) {
            badge.textContent = String(ids.length);
            badge.setAttribute('data-empty', ids.length === 0 ? 'true' : 'false');
        }
        document.querySelectorAll('.wish-btn').forEach(function(b) {
            var on = ids.indexOf(parseInt(b.dataset.productId, 10)) !== -1;
            b.classList.toggle('on', on);
            b.setAttribute('aria-pressed', on ? 'true' : 'false');
            b.setAttribute('aria-label', on ? 'Remove from wishlist' : 'Add to wishlist');
        });
    }

    document.addEventListener('click', function(e) {
        var btn = e.target.closest('.wish-btn');
        if (!btn) return;
        e.preventDefault();
        var id = parseInt(btn.dataset.productId, 10);
        if (!id) return;
        var added = toggle(id);
        if (window.Cartora && window.Cartora.toast) {
            window.Cartora.toast(added ? 'Saved to your wishlist' : 'Removed from your wishlist', false);
        }
        // On the wishlist page, a removed product leaves the page
        var card = btn.closest('#wishGrid .product-card');
        if (card && !added) { card.remove(); document.dispatchEvent(new Event('wishlist-changed')); }
    });

    window.addEventListener('storage', function(e) { if (e.key === KEY) refresh(); });

    window.CartoraWishlist = { get: get, has: has, toggle: toggle, refresh: refresh };
    refresh();
})();
