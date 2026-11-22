(function() {
    // ------------------------------------------------------------
    // GALLERY
    // ------------------------------------------------------------
    var gallery = document.getElementById('gallery');
    if (!gallery) return;

    var mainImg = document.getElementById('mainImage');
    var mainBox = document.getElementById('galleryMain');
    var counter = document.getElementById('gCount');
    var thumbs = Array.prototype.slice.call(document.querySelectorAll('#thumbs .thumb'));
    var lightbox = document.getElementById('lightbox');
    var lbImage = document.getElementById('lbImage');

    var sources = thumbs.length
        ? thumbs.map(function(t) { return { src: t.dataset.src, alt: t.dataset.alt }; })
        : [{ src: mainImg.getAttribute('src'), alt: mainImg.alt }];

    var current = 0;
    var swiped = false;

    function show(index) {
        current = (index + sources.length) % sources.length;
        mainImg.src = sources[current].src;
        mainImg.alt = sources[current].alt;
        thumbs.forEach(function(t, i) { t.classList.toggle('active', i === current); });
        if (counter) counter.textContent = (current + 1) + ' / ' + sources.length;
        if (thumbs[current]) {
            thumbs[current].scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'smooth' });
        }
        if (lightbox && !lightbox.hidden) {
            lbImage.src = sources[current].src;
        }
    }

    // thumbnails
    thumbs.forEach(function(t, i) {
        t.addEventListener('click', function() { show(i); });
    });

    // arrows
    var prev = document.getElementById('gPrev');
    var next = document.getElementById('gNext');
    if (prev) prev.addEventListener('click', function(e) { e.stopPropagation(); show(current - 1); });
    if (next) next.addEventListener('click', function(e) { e.stopPropagation(); show(current + 1); });

    // keyboard (click the gallery or press Tab to focus it first)
    gallery.addEventListener('keydown', function(e) {
        if (e.key === 'ArrowLeft') { show(current - 1); }
        if (e.key === 'ArrowRight') { show(current + 1); }
    });

    // swipe on phones
    var startX = 0, startY = 0;
    mainBox.addEventListener('touchstart', function(e) {
        startX = e.changedTouches[0].clientX;
        startY = e.changedTouches[0].clientY;
        swiped = false;
    }, { passive: true });
    mainBox.addEventListener('touchend', function(e) {
        var dx = e.changedTouches[0].clientX - startX;
        var dy = e.changedTouches[0].clientY - startY;
        if (Math.abs(dx) > 40 && Math.abs(dx) > Math.abs(dy)) {
            swiped = true;
            show(dx < 0 ? current + 1 : current - 1);
        }
    }, { passive: true });

    // hover zoom (laptops with a mouse only)
    if (window.matchMedia('(hover: hover)').matches) {
        mainBox.addEventListener('mousemove', function(e) {
            var r = mainBox.getBoundingClientRect();
            var x = ((e.clientX - r.left) / r.width) * 100;
            var y = ((e.clientY - r.top) / r.height) * 100;
            mainImg.style.transformOrigin = x + '% ' + y + '%';
            mainBox.classList.add('zoom');
        });
        mainBox.addEventListener('mouseleave', function() {
            mainBox.classList.remove('zoom');
            mainImg.style.transformOrigin = 'center';
        });
    }

    // ------------------------------------------------------------
    // FULL-SCREEN VIEWER
    // ------------------------------------------------------------
    function openViewer() {
        lbImage.src = sources[current].src;
        lightbox.hidden = false;
        document.body.style.overflow = 'hidden';
    }
    function closeViewer() {
        lightbox.hidden = true;
        document.body.style.overflow = '';
    }

    mainImg.addEventListener('click', function() {
        if (swiped) { swiped = false; return; }   // a swipe is not a click
        openViewer();
    });
    document.getElementById('lbClose').addEventListener('click', closeViewer);
    lightbox.addEventListener('click', function(e) {
        if (e.target === lightbox) closeViewer();
    });
    var lbPrev = document.getElementById('lbPrev');
    var lbNext = document.getElementById('lbNext');
    if (lbPrev) lbPrev.addEventListener('click', function() { show(current - 1); });
    if (lbNext) lbNext.addEventListener('click', function() { show(current + 1); });

    document.addEventListener('keydown', function(e) {
        if (lightbox.hidden) return;
        if (e.key === 'Escape') closeViewer();
        if (e.key === 'ArrowLeft') show(current - 1);
        if (e.key === 'ArrowRight') show(current + 1);
    });

    // ------------------------------------------------------------
    // QUANTITY PICKER
    // ------------------------------------------------------------
    var qty = document.getElementById('qty');
    if (qty) {
        var max = parseInt(qty.max, 10) || 1;

        function clamp(v) {
            v = parseInt(v, 10);
            if (isNaN(v) || v < 1) v = 1;
            if (v > max) v = max;
            return v;
        }

        document.getElementById('qtyMinus').addEventListener('click', function() {
            qty.value = clamp(parseInt(qty.value, 10) - 1);
        });
        document.getElementById('qtyPlus').addEventListener('click', function() {
            qty.value = clamp(parseInt(qty.value, 10) + 1);
        });
        qty.addEventListener('change', function() { qty.value = clamp(qty.value); });
    }

    // The cart script asks for the quantity and size the shopper chose
    window.getSelectedQuantity = function() {
        return qty ? parseInt(qty.value, 10) || 1 : 1;
    };

    // ------------------------------------------------------------
    // SIZE PICKER
    // ------------------------------------------------------------
    var sizeBtns = Array.prototype.slice.call(document.querySelectorAll('.size-btn:not([disabled])'));
    var chosenSize = null;
    var sizeMsg = document.getElementById('sizeMsg');

    sizeBtns.forEach(function(b) {
        b.addEventListener('click', function() {
            sizeBtns.forEach(function(o) {
                o.classList.remove('active');
                o.setAttribute('aria-pressed', 'false');
            });
            b.classList.add('active');
            b.setAttribute('aria-pressed', 'true');
            chosenSize = { name: b.dataset.size, stock: parseInt(b.dataset.stock, 10) || 0 };

            if (qty) {
                qty.max = String(Math.min(chosenSize.stock, 99));
                max = parseInt(qty.max, 10) || 1;
                qty.value = Math.min(parseInt(qty.value, 10) || 1, max);
            }
            if (sizeMsg) {
                sizeMsg.textContent = chosenSize.stock <= 5 ? 'Only ' + chosenSize.stock + ' left in size ' + chosenSize.name : '';
            }
        });
    });

    window.getSelectedSize = function() { return chosenSize; };
})();