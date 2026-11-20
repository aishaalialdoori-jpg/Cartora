(function () {
    var form = document.getElementById('productForm');
    if (!form) return;

    var MAX_FILES = 8;
    var MAX_BYTES = 3 * 1024 * 1024;

    // ------------------------------------------------------------
    // Web address made from the name (until the admin types their own)
    // ------------------------------------------------------------
    var nameInput = document.getElementById('Name');
    var slugInput = document.getElementById('Slug');
    var slugTouched = !!(slugInput && slugInput.value);

    function makeSlug(t) {
        return t.toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
    }
    if (slugInput) {
        slugInput.addEventListener('input', function () { slugTouched = true; });
    }
    if (nameInput && slugInput) {
        nameInput.addEventListener('input', function () {
            if (!slugTouched) slugInput.value = makeSlug(nameInput.value);
        });
    }

    // ------------------------------------------------------------
    // Existing photos: drag to reorder, arrows, delete
    // ------------------------------------------------------------
    var grid = document.getElementById('imgGrid');

    function tiles() { return Array.prototype.slice.call(grid.querySelectorAll('.img-tile')); }

    function refresh() {
        var mainSet = false;
        tiles().forEach(function (t) {
            var removing = t.querySelector('.del-box').checked;
            t.classList.toggle('removing', removing);
            var isMain = !removing && !mainSet;
            t.classList.toggle('is-main', isMain);
            if (isMain) mainSet = true;
        });
    }

    if (grid) {
        var dragging = null;

        grid.addEventListener('dragstart', function (e) {
            var t = e.target.closest('.img-tile');
            if (!t) return;
            dragging = t;
            t.classList.add('dragging');
            e.dataTransfer.effectAllowed = 'move';
            e.dataTransfer.setData('text/plain', t.getAttribute('data-id'));
        });

        grid.addEventListener('dragover', function (e) {
            e.preventDefault();
            if (!dragging) return;
            var over = e.target.closest('.img-tile');
            if (!over || over === dragging) return;
            var rect = over.getBoundingClientRect();
            var after = (e.clientX - rect.left) > rect.width / 2;
            grid.insertBefore(dragging, after ? over.nextSibling : over);
        });

        grid.addEventListener('dragend', function () {
            if (dragging) dragging.classList.remove('dragging');
            dragging = null;
            refresh();
        });

        grid.addEventListener('click', function (e) {
            var tile = e.target.closest('.img-tile');
            if (!tile) return;
            if (e.target.closest('.mv-left')) {
                var prev = tile.previousElementSibling;
                if (prev) grid.insertBefore(tile, prev);
                refresh();
            } else if (e.target.closest('.mv-right')) {
                var next = tile.nextElementSibling;
                if (next) grid.insertBefore(next, tile);
                refresh();
            }
        });

        grid.addEventListener('change', function (e) {
            if (e.target.classList.contains('del-box')) refresh();
        });

        refresh();
    }

    // ------------------------------------------------------------
    // New photos: preview and early warnings (the server checks again)
    // ------------------------------------------------------------
    var fileInput = document.getElementById('newImages');
    var preview = document.getElementById('newPreview');
    var errorBox = document.getElementById('clientImgError');

    function keptCount() {
        if (!grid) return 0;
        return tiles().filter(function (t) { return !t.querySelector('.del-box').checked; }).length;
    }

    function showPreview() {
        preview.replaceChildren();
        errorBox.textContent = '';
        var files = Array.prototype.slice.call(fileInput.files);
        var problems = [];

        if (keptCount() + files.length > MAX_FILES) {
            problems.push('A product can have up to ' + MAX_FILES + ' photos.');
        }

        files.forEach(function (f) {
            if (f.size > MAX_BYTES) problems.push(f.name + ' is bigger than 3 MB.');
            if (!/^image\/(jpeg|png|webp)$/.test(f.type)) problems.push(f.name + ' is not a JPG, PNG or WEBP picture.');

            var tile = document.createElement('div');
            tile.className = 'img-tile';
            var img = document.createElement('img');
            img.alt = '';
            img.src = URL.createObjectURL(f);
            img.onload = function () { URL.revokeObjectURL(img.src); };
            var flag = document.createElement('span');
            flag.className = 'new-flag';
            flag.textContent = 'New';
            tile.appendChild(img);
            tile.appendChild(flag);
            preview.appendChild(tile);
        });

        errorBox.textContent = problems.join(' ');
    }

    if (fileInput) {
        fileInput.addEventListener('change', showPreview);
        if (grid) grid.addEventListener('change', showPreview);
    }
})();