// "Buy again": put every item of an old order into the cart, then open the cart
(function () {
    var btn = document.getElementById('buyAgain');
    if (!btn || !window.Cartora) return;

    btn.addEventListener('click', function () {
        var items = [];
        try { items = JSON.parse(btn.getAttribute('data-items')) || []; } catch (e) { }

        items.forEach(function (i) { Cartora.add(i.id, i.qty, 0); });
        window.location.href = '/Cart';   // the cart page checks prices and stock again
    });
})();