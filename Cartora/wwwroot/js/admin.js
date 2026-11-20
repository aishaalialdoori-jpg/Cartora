(function () {
    // Open and close the sidebar on phones
    var side = document.getElementById('adminSide');
    var toggle = document.getElementById('sideToggle');
    if (side && toggle) {
        toggle.addEventListener('click', function (e) {
            e.stopPropagation();
            side.classList.toggle('open');
        });
        document.addEventListener('click', function (e) {
            if (side.classList.contains('open') && !side.contains(e.target)) {
                side.classList.remove('open');
            }
        });
    }

    // Any form with data-confirm="..." asks before it is sent
    document.querySelectorAll('form[data-confirm]').forEach(function (f) {
        f.addEventListener('submit', function (e) {
            if (!confirm(f.getAttribute('data-confirm'))) e.preventDefault();
        });
    });
})();