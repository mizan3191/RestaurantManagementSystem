window.rmsScrollTo = function (id) {
    const el = document.getElementById(id);
    if (!el) return;
    el.scrollIntoView({ behavior: 'smooth', block: 'start' });
};

window.ttInitNavScroll = function () {
    const header = document.getElementById('tt-header');
    if (!header) return;
    const onScroll = () => {
        if (window.scrollY > 12) {
            header.classList.add('is-scrolled');
        } else {
            header.classList.remove('is-scrolled');
        }
    };
    if (window._ttScrollHandler) {
        window.removeEventListener('scroll', window._ttScrollHandler);
    }
    window._ttScrollHandler = onScroll;
    window.addEventListener('scroll', onScroll, { passive: true });
    onScroll();
};

window.ttScrollContainer = function (id, delta) {
    const el = document.getElementById(id);
    if (!el) return;
    el.scrollBy({ left: delta, behavior: 'smooth' });
};

window.ttCartStorage = {
    key: 'arvex_customer_cart_v1',
    load: function () {
        try {
            return localStorage.getItem(this.key) || '[]';
        } catch {
            return '[]';
        }
    },
    save: function (json) {
        try {
            localStorage.setItem(this.key, json || '[]');
        } catch {
        }
    },
    clear: function () {
        try {
            localStorage.removeItem(this.key);
        } catch {
        }
    }
};
