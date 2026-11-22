(function() {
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
        slugInput.addEventListener('input', function() { slugTouched = true; });
    }
    if (nameInput && slugInput) {
        nameInput.addEventListener('input', function() {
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
        tiles().forEach(function(t) {
            var removing = t.querySelector('.del-box').checked;
            t.classList.toggle('removing', removing);
            var isMain = !removing && !mainSet;
            t.classList.toggle('is-main', isMain);
            if (isMain) mainSet = true;
        });
    }

    if (grid) {
        var dragging = null;

        grid.addEventListener('dragstart', function(e) {
            var t = e.target.closest('.img-tile');
            if (!t) return;
            dragging = t;
            t.classList.add('dragging');
            e.dataTransfer.effectAllowed = 'move';
            e.dataTransfer.setData('text/plain', t.getAttribute('data-id'));
        });

        grid.addEventListener('dragover', function(e) {
            e.preventDefault();
            if (!dragging) return;
            var over = e.target.closest('.img-tile');
            if (!over || over === dragging) return;
            var rect = over.getBoundingClientRect();
            var after = (e.clientX - rect.left) > rect.width / 2;
            grid.insertBefore(dragging, after ? over.nextSibling : over);
        });

        grid.addEventListener('dragend', function() {
            if (dragging) dragging.classList.remove('dragging');
            dragging = null;
            refresh();
        });

        grid.addEventListener('click', function(e) {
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

        grid.addEventListener('change', function(e) {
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
        return tiles().filter(function(t) { return !t.querySelector('.del-box').checked; }).length;
    }

    function showPreview() {
        preview.replaceChildren();
        errorBox.textContent = '';
        var files = Array.prototype.slice.call(fileInput.files);
        var problems = [];

        if (keptCount() + files.length > MAX_FILES) {
            problems.push('A product can have up to ' + MAX_FILES + ' photos.');
        }

        files.forEach(function(f) {
            if (f.size > MAX_BYTES) problems.push(f.name + ' is bigger than 3 MB.');
            if (!/^image\/(jpeg|png|webp)$/.test(f.type)) problems.push(f.name + ' is not a JPG, PNG or WEBP picture.');

            var tile = document.createElement('div');
            tile.className = 'img-tile';
            var img = document.createElement('img');
            img.alt = '';
            img.src = URL.createObjectURL(f);
            img.onload = function() { URL.revokeObjectURL(img.src); };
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
// ------------------------------------------------------------
// Sizes: show/hide the box, add rows, fill presets
// ------------------------------------------------------------
(function() {
    var form = document.getElementById('productForm');
    var toggle = document.getElementById('HasSizes');
    var box = document.getElementById('sizesBox');
    var rows = document.getElementById('sizeRows');
    var plain = document.getElementById('plainStock');
    var addBtn = document.getElementById('addSize');
    if (!form || !toggle || !box || !rows) return;

    function update() {
        box.hidden = !toggle.checked;
        if (plain) plain.hidden = toggle.checked;
    }

    function addRow(name, stock) {
        var i = rows.querySelectorAll('.size-row').length;
        var row = document.createElement('div');
        row.className = 'size-row';

        var n = document.createElement('input');
        n.className = 'input'; n.maxLength = 20; n.placeholder = 'Size, e.g. M';
        n.name = 'Sizes[' + i + '].Name'; n.value = name || '';
        n.setAttribute('aria-label', 'Size name');

        var q = document.createElement('input');
        q.className = 'input'; q.type = 'number'; q.min = '0'; q.step = '1';
        q.name = 'Sizes[' + i + '].StockQuantity'; q.value = stock == null ? 0 : stock;
        q.setAttribute('aria-label', 'Stock');

        var label = document.createElement('label');
        label.className = 'size-avail';
        var c = document.createElement('input');
        c.type = 'checkbox'; c.name = 'Sizes[' + i + '].IsAvailable'; c.value = 'true'; c.checked = true;
        label.appendChild(c);
        label.appendChild(document.createTextNode(' Available'));

        var h = document.createElement('input');
        h.type = 'hidden'; h.name = 'Sizes[' + i + '].IsAvailable'; h.value = 'false';

        row.appendChild(n); row.appendChild(q); row.appendChild(label); row.appendChild(h);
        rows.appendChild(row);
    }

    toggle.addEventListener('change', update);
    if (addBtn) addBtn.addEventListener('click', function() { addRow('', 0); });

    box.addEventListener('click', function(e) {
        var b = e.target.closest('[data-preset]');
        if (!b) return;
        // Remove empty rows, then add the preset sizes that are not there yet
        Array.prototype.slice.call(rows.querySelectorAll('.size-row')).forEach(function(r) {
            if (!r.querySelector('input').value.trim()) r.remove();
        });
        var have = Array.prototype.map.call(rows.querySelectorAll('.size-row > input:first-child'), function(i) { return i.value.trim().toUpperCase(); });
        b.getAttribute('data-preset').split(',').forEach(function(s) {
            if (have.indexOf(s.toUpperCase()) === -1) addRow(s, 0);
        });
        renumber();
    });

    // Keeps the row numbers 0,1,2... in order before sending
    function renumber() {
        Array.prototype.slice.call(rows.querySelectorAll('.size-row')).forEach(function(r, i) {
            Array.prototype.slice.call(r.querySelectorAll('input')).forEach(function(inp) {
                inp.name = inp.name.replace(/Sizes\[\d+\]/, 'Sizes[' + i + ']');
            });
        });
    }
    form.addEventListener('submit', renumber);

    update();
})();
