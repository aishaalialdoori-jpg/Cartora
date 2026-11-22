(function() {
    // The "your account is approved" bar shows until the person dismisses it
    var bar = document.getElementById('roleNotice');
    if (!bar) return;

    var key = bar.getAttribute('data-key');
    try { if (localStorage.getItem(key) === '1') return; } catch (e) { }

    bar.hidden = false;

    var close = bar.querySelector('[data-notice-close]');
    if (close) {
        close.addEventListener('click', function() {
            bar.hidden = true;
            try { localStorage.setItem(key, '1'); } catch (e) { }
        });
    }
})();