(function () {
    var bar = document.getElementById('offerBar');
    var modal = document.getElementById('offerModal');
    if (!bar || !modal) return;          // no active welcome code: nothing to do

    var SEEN = 'cartora_welcome_seen';   // pop-up already shown to this visitor
    var USED = 'cartora_welcome_used';   // code already used (set by checkout in Part 10)
    var DELAY_MS = 2500;                 // wait before showing the pop-up

    function read(key) { try { return localStorage.getItem(key); } catch (e) { return null; } }
    function write(key, val) { try { localStorage.setItem(key, val); } catch (e) { } }

    // A customer who already used the code doesn't need the offer any more
    if (read(USED)) {
        bar.hidden = true;
        modal.hidden = true;
        return;
    }

    // ------------------------------------------------------------
    // COPY
    // ------------------------------------------------------------
    function copyText(text) {
        if (navigator.clipboard && window.isSecureContext) {
            return navigator.clipboard.writeText(text);
        }
        // Older browsers: copy through a hidden text box
        return new Promise(function (resolve, reject) {
            var box = document.createElement('textarea');
            box.value = text;
            box.setAttribute('readonly', '');
            box.style.position = 'fixed';
            box.style.opacity = '0';
            document.body.appendChild(box);
            box.select();
            var ok = false;
            try { ok = document.execCommand('copy'); } catch (e) { ok = false; }
            box.remove();
            ok ? resolve() : reject();
        });
    }

    function say(message) {
        if (window.Cartora && Cartora.toast) { Cartora.toast(message, false); }
    }

    document.querySelectorAll('[data-copy-code]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var code = btn.getAttribute('data-copy-code');
            var label = btn.querySelector('.oc-label');
            var original = label ? label.textContent : '';

            copyText(code).then(function () {
                write(SEEN, '1');
                if (label) {
                    label.textContent = 'Copied \u2713';
                    setTimeout(function () { label.textContent = original; }, 1800);
                }
                say('Code ' + code + ' copied. Paste it at checkout.');
            }).catch(function () {
                say('Could not copy automatically. Your code is ' + code);
            });
        });
    });

    // ------------------------------------------------------------
    // SHOW / HIDE THE POP-UP
    // ------------------------------------------------------------
    var lastFocus = null;

    function openModal() {
        lastFocus = document.activeElement;
        modal.hidden = false;
        document.body.classList.add('modal-open');
        write(SEEN, '1');                       // shown once only
        var close = modal.querySelector('.offer-close');
        if (close) close.focus();
    }

    function closeModal() {
        if (modal.hidden) return;
        modal.hidden = true;
        document.body.classList.remove('modal-open');
        if (lastFocus && lastFocus.focus) lastFocus.focus();
    }

    modal.querySelectorAll('[data-offer-close]').forEach(function (el) {
        el.addEventListener('click', closeModal);
    });
    modal.addEventListener('click', function (e) {
        if (e.target === modal) closeModal();   // click on the dark background
    });
    document.addEventListener('keydown', function (e) {
        if (!modal.hidden && e.key === 'Escape') closeModal();
    });

    // Keep keyboard focus inside the pop-up while it is open
    modal.addEventListener('keydown', function (e) {
        if (e.key !== 'Tab') return;
        var items = modal.querySelectorAll('a[href], button:not([disabled])');
        if (!items.length) return;
        var first = items[0];
        var last = items[items.length - 1];
        if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
        else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    });

    // Show it to first-time visitors only, and never during checkout
    var onCheckout = /^\/checkout/i.test(window.location.pathname);
    if (!read(SEEN) && !onCheckout) {
        setTimeout(openModal, DELAY_MS);
    }
})();