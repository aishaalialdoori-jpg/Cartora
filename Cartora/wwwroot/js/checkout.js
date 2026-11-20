(function () {
    var form = document.getElementById('checkoutForm');
    if (!form || !window.Cartora) return;

    var layout = document.getElementById('checkoutLayout');
    var emptyState = document.getElementById('emptyState');
    var linesBox = document.getElementById('coLines');
    var totalsBox = document.getElementById('coTotals');
    var codeInput = document.getElementById('codeInput');
    var applyBtn = document.getElementById('applyBtn');
    var codeMsg = document.getElementById('codeMsg');
    var errorBox = document.getElementById('formErrors');
    var placeBtn = document.getElementById('placeOrderBtn');
    var cardEnabled = form.getAttribute('data-card-enabled') === 'true';
    var token = document.querySelector('input[name="__RequestVerificationToken"]').value;

    var cart = null;      // the latest answer from /Cart/Lines
    var applied = null;   // the latest good answer from /Checkout/ApplyCode
    var busy = false;

    // ------------------------------------------------------------
    // helpers
    // ------------------------------------------------------------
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

    function postJson(url, body) {
        return fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token },
            body: JSON.stringify(body)
        }).then(function (r) {
            if (!r.ok) throw new Error('Server error ' + r.status);
            return r.json();
        });
    }

    function value(id) { return document.getElementById(id).value.trim(); }
    function method() { return form.querySelector('input[name="paymentMethod"]:checked').value; }

    function clearErrors() {
        errorBox.hidden = true;
        errorBox.textContent = '';
        form.querySelectorAll('[data-error-for]').forEach(function (s) { s.textContent = ''; });
        document.querySelectorAll('.co-summary [data-error-for]').forEach(function (s) { s.textContent = ''; });
    }

    function showFieldErrors(errors) {
        Object.keys(errors || {}).forEach(function (key) {
            var span = document.querySelector('[data-error-for="' + key + '"]');
            if (span) span.textContent = errors[key];
        });
    }

    // ------------------------------------------------------------
    // load the cart and draw the summary
    // ------------------------------------------------------------
    function showEmpty() {
        layout.hidden = true;
        emptyState.hidden = false;
    }

    function loadCart() {
        var lines = Cartora.getLines();
        if (lines.length === 0) { showEmpty(); return; }

        fetch('/Cart/Lines', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(lines)
        })
        .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
        .then(function (data) {
            Cartora.setLines(data.lines.map(function (l) { return { id: l.id, qty: l.qty }; }), true);
            if (data.lines.length === 0) { showEmpty(); return; }
            cart = data;
            if (applied) { applyCode(true); } else { render(); }
        })
        .catch(function () {
            linesBox.replaceChildren(el('p', { class: 'code-msg bad', text: 'We could not load your order. Please refresh the page.' }));
        });
    }

    function render() {
        linesBox.replaceChildren.apply(linesBox, cart.lines.map(function (l) {
            var img = el('img', { src: l.image, alt: '', loading: 'lazy' });
            img.onerror = function () { img.onerror = null; img.src = '/images/placeholder.svg'; };
            return el('div', { class: 'co-line' }, [
                img,
                el('div', { class: 'nm' }, [l.name, el('small', { text: 'Qty ' + l.qty + ' x ' + l.priceText })]),
                el('div', { class: 'pr', text: l.lineTotalText })
            ]);
        }));

        var t = applied ? applied : {
            subtotalText: cart.subtotalText, shippingText: cart.shippingText, totalText: cart.totalText
        };

        var rows = [row('Subtotal', t.subtotalText)];
        if (applied && applied.discount > 0) {
            rows.push(row('Discount (' + applied.code + ')', applied.discountText, 'discount'));
        }
        rows.push(row('Delivery', t.shippingText));
        rows.push(row('Total', t.totalText, 'total'));
        totalsBox.replaceChildren.apply(totalsBox, rows);

        updateButton();
    }

    function row(label, text, extra) {
        return el('div', { class: 'sum-row' + (extra ? ' ' + extra : '') }, [
            el('span', { text: label }), el('span', { text: text })
        ]);
    }

    function updateButton() {
        if (busy) return;
        var total = applied ? applied.totalText : (cart ? cart.totalText : '');
        placeBtn.textContent = method() === 'card'
            ? 'Pay ' + total + ' with card'
            : 'Place order (pay on delivery)';
    }

    // ------------------------------------------------------------
    // discount code
    // ------------------------------------------------------------
    function setCodeMessage(text, ok, withRemove) {
        codeMsg.className = 'code-msg ' + (ok ? 'ok' : 'bad');
        codeMsg.textContent = text;
        if (withRemove) {
            var rm = el('button', { type: 'button', class: 'link-btn', text: 'Remove' });
            rm.addEventListener('click', removeCode);
            codeMsg.appendChild(rm);
        }
    }

    function removeCode() {
        applied = null;
        codeInput.value = '';
        codeMsg.textContent = '';
        codeMsg.className = 'code-msg';
        render();
    }

    function applyCode(silent) {
        var code = (applied ? applied.code : codeInput.value).trim();
        if (!code) { setCodeMessage('Please enter a code.', false); return; }

        applyBtn.disabled = true;
        postJson('/Checkout/ApplyCode', {
            code: code,
            email: value('email'),
            lines: Cartora.getLines()
        })
        .then(function (r) {
            if (r.valid) {
                applied = r;
                codeInput.value = r.code;
                render();
                setCodeMessage('Code ' + r.code + ' applied. You save ' + r.discountText.replace('-', '') + '.', true, true);
            } else {
                applied = null;
                render();
                setCodeMessage(r.message, false);
            }
        })
        .catch(function () { setCodeMessage('We could not check that code. Please try again.', false); })
        .finally(function () { applyBtn.disabled = false; });
    }

    applyBtn.addEventListener('click', function () { applyCode(false); });
    codeInput.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') { e.preventDefault(); applyCode(false); }
    });

    // The welcome code depends on the email, so check again if the email changes
    document.getElementById('email').addEventListener('change', function () {
        if (applied) applyCode(true);
    });

    form.querySelectorAll('input[name="paymentMethod"]').forEach(function (r) {
        r.addEventListener('change', updateButton);
    });

    // ------------------------------------------------------------
    // place the order
    // ------------------------------------------------------------
    form.addEventListener('submit', function (e) {
        e.preventDefault();
        if (busy) return;

        clearErrors();
        if (!form.checkValidity()) { form.reportValidity(); return; }

        busy = true;
        placeBtn.disabled = true;
        placeBtn.textContent = 'Placing your order...';

        postJson('/Checkout/PlaceOrder', {
            fullName: value('fullName'),
            email: value('email'),
            phone: value('phone'),
            address: value('address'),
            city: value('city'),
            notes: value('notes'),
            paymentMethod: method(),
            discountCode: applied ? applied.code : (codeInput.value.trim() || null),
            lines: Cartora.getLines()
        })
        .then(function (r) {
            if (r.ok) {
                placeBtn.textContent = method() === 'card' ? 'Taking you to the secure payment page...' : 'Done!';
                window.location.href = r.redirectUrl;   // the cart is emptied on the thank-you page
                return;
            }
            // something to fix: show it and let the shopper try again
            busy = false;
            placeBtn.disabled = false;
            errorBox.textContent = r.message || 'Something went wrong. Please try again.';
            errorBox.hidden = false;
            showFieldErrors(r.errors);
            errorBox.scrollIntoView({ behavior: 'smooth', block: 'center' });
            loadCart();   // stock or prices may have changed
            updateButton();
        })
        .catch(function () {
            busy = false;
            placeBtn.disabled = false;
            errorBox.textContent = 'We could not place your order. Please check your connection and try again.';
            errorBox.hidden = false;
            updateButton();
        });
    });

    loadCart();
})();