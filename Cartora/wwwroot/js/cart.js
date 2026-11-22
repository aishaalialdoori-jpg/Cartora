(function() {
    var KEY = 'cartora_cart_v1';   // the name of the box in the browser's storage
    var MAX_PER_ITEM = 99;

    // ------------------------------------------------------------
    // Reading and saving the cart: a list like [{ id: 4, qty: 2, size: "M" }]
    // ------------------------------------------------------------
    function isValid(line) {
        return line && Number.isInteger(line.id) && line.id > 0 &&
            Number.isInteger(line.qty) && line.qty > 0;
    }

    function getLines() {
        try {
            var raw = localStorage.getItem(KEY);
            var data = raw ? JSON.parse(raw) : [];
            if (!Array.isArray(data)) return [];
            return data.filter(isValid).map(function(l) {
                return { id: l.id, qty: l.qty, size: typeof l.size === 'string' && l.size ? l.size : null };
            });
        } catch (e) {
            return [];
        }
    }

    function same(l, id, size) {
        return l.id === id && (l.size || null) === (size || null);
    }

    // The discount code the shopper picked in the cart (applied at checkout)
    var CODE_KEY = 'cartora_code_v1';
    function getCode() {
        try { return localStorage.getItem(CODE_KEY) || ''; } catch (e) { return ''; }
    }
    function setCode(code) {
        try {
            if (code) localStorage.setItem(CODE_KEY, code); else localStorage.removeItem(CODE_KEY);
        } catch (e) { }
    }

    function setLines(lines, quiet) {
        try {
            localStorage.setItem(KEY, JSON.stringify(lines));
        } catch (e) { /* storage blocked: cart will not be remembered */ }
        updateBadge(!quiet);
    }

    function count() {
        return getLines().reduce(function(sum, l) { return sum + l.qty; }, 0);
    }

    // ------------------------------------------------------------
    // Header badge
    // ------------------------------------------------------------
    function updateBadge(bump) {
        var badge = document.getElementById('cartCount');
        if (!badge) return;
        var n = count();
        badge.textContent = n > 99 ? '99+' : String(n);
        badge.setAttribute('data-empty', n === 0 ? 'true' : 'false');
        if (bump && n > 0) {
            badge.classList.remove('bump');
            void badge.offsetWidth;          // restarts the animation
            badge.classList.add('bump');
        }
    }

    // ------------------------------------------------------------
    // Pop-up messages (toasts)
    // ------------------------------------------------------------
    function toast(message, withCartLink) {
        var box = document.getElementById('toasts');
        if (!box) {
            box = document.createElement('div');
            box.id = 'toasts';
            box.setAttribute('aria-live', 'polite');
            document.body.appendChild(box);
        }
        var t = document.createElement('div');
        t.className = 'toast';

        var text = document.createElement('span');
        text.textContent = message;
        t.appendChild(text);

        if (withCartLink) {
            var link = document.createElement('a');
            link.href = '/Cart';
            link.textContent = 'View cart';
            t.appendChild(link);
        }

        box.appendChild(t);
        setTimeout(function() {
            t.classList.add('out');
            setTimeout(function() { t.remove(); }, 300);
        }, 3200);
    }

    // ------------------------------------------------------------
    // Cart actions
    // ------------------------------------------------------------
    function add(id, qty, stock, size) {
        size = size || null;
        var lines = getLines();
        var line = lines.find(function(l) { return same(l, id, size); });
        var current = line ? line.qty : 0;
        var cap = stock > 0 ? Math.min(stock, MAX_PER_ITEM) : MAX_PER_ITEM;
        var next = Math.min(current + qty, cap);

        if (next <= current) {
            return { added: 0, capped: true };
        }
        if (line) { line.qty = next; } else { lines.push({ id: id, qty: next, size: size }); }
        setLines(lines);
        return { added: next - current, capped: next < current + qty };
    }

    function setQty(id, size, qty) {
        var lines = getLines();
        var line = lines.find(function(l) { return same(l, id, size); });
        if (!line) return;
        if (qty < 1) {
            lines = lines.filter(function(l) { return !same(l, id, size); });
        } else {
            line.qty = Math.min(qty, MAX_PER_ITEM);
        }
        setLines(lines);
    }

    function remove(id, size) {
        setLines(getLines().filter(function(l) { return !same(l, id, size); }));
    }

    function clear() {
        setLines([]);
        setCode('');
    }

    // ------------------------------------------------------------
    // Clicks on any "Add to cart" button
    // ------------------------------------------------------------
    document.addEventListener('click', function(e) {
        var btn = e.target.closest('.add-to-cart');
        if (!btn || btn.disabled) return;

        var id = parseInt(btn.dataset.productId, 10);
        var stock = parseInt(btn.dataset.stock, 10) || 0;
        if (!id) return;

        // On the product page, use the quantity and size chosen there
        var qty = 1;
        var size = null;
        if (btn.closest('.product-info, .sticky-buy')) {
            if (typeof window.getSelectedQuantity === 'function') qty = window.getSelectedQuantity();
            if (btn.dataset.hasSizes === 'true') {
                var picked = typeof window.getSelectedSize === 'function' ? window.getSelectedSize() : null;
                if (!picked) {
                    toast('Please choose a size first.', false);
                    return;
                }
                size = picked.name;
                stock = picked.stock;
            }
        }

        var result = add(id, qty, stock, size);

        if (result.added === 0) {
            toast('You already have the most we can offer of this item.', true);
            return;
        }

        toast(result.capped
            ? 'Added ' + result.added + ' (that is all we have in stock).'
            : 'Added to your cart', true);

        // Brief confirmation on the button itself
        if (!btn.dataset.label) { btn.dataset.label = btn.textContent.trim(); }
        btn.textContent = 'Added';
        btn.classList.add('added');
        setTimeout(function() {
            btn.textContent = btn.dataset.label;
            btn.classList.remove('added');
        }, 1300);
    });

    // Keep the badge right when the cart changes in another tab
    window.addEventListener('storage', function(e) {
        if (e.key === KEY) updateBadge(false);
    });

    // Share the tools with other scripts (the cart page, checkout later)
    window.Cartora = {
        getLines: getLines,
        setLines: setLines,
        add: add,
        setQty: setQty,
        remove: remove,
        clear: clear,
        count: count,
        getCode: getCode,
        setCode: setCode,
        toast: toast
    };

    updateBadge(false);
})();