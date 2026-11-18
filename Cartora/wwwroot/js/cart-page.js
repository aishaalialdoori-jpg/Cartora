(function () {
    var root = document.getElementById('cartRoot');
    if (!root || !window.Cartora) return;

    var timer = null;

    // Small helper to build page elements safely (text is never treated as HTML)
    function el(tag, attrs, kids) {
        var n = document.createElement(tag);
        if (attrs) {
            Object.keys(attrs).forEach(function (k) {
                if (k === 'class') n.className = attrs[k];
                else if (k === 'text') n.textContent = attrs[k];
                else n.setAttribute(k, attrs[k]);
            });
        }
        (kids || []).forEach(function (c) {
            if (c === null || c === undefined) return;
            n.appendChild(typeof c === 'string' ? document.createTextNode(c) : c);
        });
        return n;
    }

    // ------------------------------------------------------------
    // Ask the server for real prices and stock, then draw the cart
    // ------------------------------------------------------------
    function load() {
        var lines = Cartora.getLines();
        if (lines.length === 0) { renderEmpty(); return; }

        fetch('/Cart/Lines', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(lines)
        })
        .then(function (r) {
            if (!r.ok) throw new Error('Server error');
            return r.json();
        })
        .then(function (data) {
            // Save the server's corrections (stock limits, removed items)
            Cartora.setLines(data.lines.map(function (l) { return { id: l.id, qty: l.qty }; }), true);
            if (data.lines.length === 0) {
                renderEmpty(data.messages);
            } else {
                render(data);
            }
        })
        .catch(function () {
            root.replaceChildren(el('div', { class: 'cart-notice', text: 'We could not load your cart. Please refresh the page.' }));
        });
    }

    function changeQty(id, qty) {
        Cartora.setQty(id, qty);
        clearTimeout(timer);
        timer = setTimeout(load, 250);
    }

    // ------------------------------------------------------------
    // Drawing
    // ------------------------------------------------------------
    function renderEmpty(messages) {
        var kids = (messages || []).map(function (m) {
            return el('div', { class: 'cart-notice', role: 'status', text: m });
        });
        kids.push(el('div', { class: 'cart-empty' }, [
            el('div', { class: 'ico', 'aria-hidden': 'true', text: '\uD83D\uDED2' }),
            el('h2', { text: 'Your cart is empty' }),
            el('p', { text: 'Looks like you have not added anything yet.' }),
            el('a', { class: 'btn btn-primary', href: '/Products', text: 'Start shopping' })
        ]));
        root.replaceChildren.apply(root, kids);
    }

    function lineRow(l) {
        var img = el('img', { src: l.image, alt: l.name, loading: 'lazy' });
        img.onerror = function () { img.onerror = null; img.src = '/images/placeholder.svg'; };

        var info = el('div', { class: 'cl-info' }, [
            l.brand ? el('p', { class: 'cl-brand', text: l.brand }) : null,
            el('a', { class: 'cl-name', href: '/Products/Details/' + encodeURIComponent(l.slug), text: l.name }),
            el('p', { class: 'cl-price', text: l.priceText + ' each' })
        ]);

        var minus = el('button', { type: 'button', 'aria-label': 'Decrease quantity', text: '\u2212' });
        var plus = el('button', { type: 'button', 'aria-label': 'Increase quantity', text: '+' });
        var input = el('input', { type: 'number', min: '1', max: String(l.stock), value: String(l.qty), inputmode: 'numeric', 'aria-label': 'Quantity of ' + l.name });
        if (l.qty <= 1) minus.disabled = true;
        if (l.qty >= l.stock) plus.disabled = true;

        minus.addEventListener('click', function () { changeQty(l.id, l.qty - 1); });
        plus.addEventListener('click', function () { changeQty(l.id, l.qty + 1); });
        input.addEventListener('change', function () {
            var v = parseInt(input.value, 10);
            if (isNaN(v) || v < 1) v = 1;
            if (v > l.stock) v = l.stock;
            changeQty(l.id, v);
        });

        var qty = el('div', { class: 'qty cl-qty', role: 'group', 'aria-label': 'Quantity' }, [minus, input, plus]);

        var remove = el('button', { type: 'button', class: 'cl-remove', 'aria-label': 'Remove ' + l.name, text: 'Remove' });
        remove.addEventListener('click', function () {
            Cartora.remove(l.id);
            load();
        });

        return el('div', { class: 'cart-line' }, [
            el('div', { class: 'cl-img' }, [img]),
            info,
            qty,
            el('div', { class: 'cl-total', text: l.lineTotalText }),
            remove
        ]);
    }

    function summaryBox(data) {
        var freeMsg = data.remainingForFree > 0
            ? 'Add ' + data.remainingText + ' more for free delivery'
            : 'You have unlocked free delivery!';

        var bar = el('div', { class: 'bar' }, [el('span')]);
        bar.firstChild.style.width = data.progressPercent + '%';

        return el('aside', { class: 'cart-summary', 'aria-label': 'Order summary' }, [
            el('h2', { text: 'Order summary' }),
            el('div', { class: 'ship-progress' }, [el('p', { class: 'ship-msg', text: freeMsg }), bar]),
            el('div', { class: 'sum-row' }, [el('span', { text: 'Subtotal (' + data.itemCount + (data.itemCount === 1 ? ' item)' : ' items)') }), el('span', { text: data.subtotalText })]),
            el('div', { class: 'sum-row' }, [el('span', { text: 'Delivery' }), el('span', { text: data.shippingText })]),
            el('div', { class: 'sum-row total' }, [el('span', { text: 'Total' }), el('span', { text: data.totalText })]),
            el('a', { class: 'btn btn-primary btn-block', href: '/Checkout', text: 'Proceed to checkout' }),
            el('p', { class: 'sum-note', text: 'Discount codes are applied at checkout. Pay by card or cash on delivery.' })
        ]);
    }

    function render(data) {
        var notices = (data.messages || []).map(function (m) {
            return el('div', { class: 'cart-notice', role: 'status', text: m });
        });

        var clearBtn = el('button', { type: 'button', class: 'link-btn', text: 'Clear cart' });
        clearBtn.addEventListener('click', function () {
            if (confirm('Remove everything from your cart?')) {
                Cartora.clear();
                load();
            }
        });

        var left = el('div', null, notices.concat([
            el('div', { class: 'cart-lines' }, data.lines.map(lineRow)),
            el('div', { class: 'cart-actions' }, [
                el('a', { href: '/Products', text: '\u2190 Continue shopping' }),
                clearBtn
            ])
        ]));

        root.replaceChildren(el('div', { class: 'cart-layout' }, [left, summaryBox(data)]));
    }

    load();
})();