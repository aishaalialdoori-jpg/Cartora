(function() {
    var grid = document.getElementById('wishGrid');
    var empty = document.getElementById('wishEmpty');
    if (!grid || !window.CartoraWishlist) return;

    function load() {
        var ids = CartoraWishlist.get();
        if (!ids.length) { grid.replaceChildren(); empty.hidden = false; return; }
        empty.hidden = true;

        fetch('/Wishlist/Items', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(ids)
        })
            .then(function(r) { if (!r.ok) throw new Error(); return r.text(); })
            .then(function(html) {
                // The server sends our own product cards (all text is encoded there)
                grid.innerHTML = html;
                CartoraWishlist.refresh();
                if (!grid.querySelector('.product-card')) empty.hidden = false;
            })
            .catch(function() { grid.textContent = 'We could not load your wishlist. Please refresh the page.'; });
    }

    document.addEventListener('wishlist-changed', function() {
        if (!grid.querySelector('.product-card')) empty.hidden = false;
    });

    load();
})();
