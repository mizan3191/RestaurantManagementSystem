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

// Scroll-spy for the customer menu: keeps the category tab highlighted for the
// section currently under the sticky category bar while the page is scrolled.
window.rmsMenuScrollSpy = {
    _ref: null,
    _sections: [],
    _active: null,
    _observer: null,
    _onScroll: null,
    _onScrollEnd: null,
    _raf: 0,
    _retryTimer: 0,
    _scrollToken: 0,
    _scrollTimer: 0,
    _finishHandler: null,
    _suppress: false,
    _lastCheck: 0,

    init: function (dotNetRef) {
        this.dispose();
        this._ref = dotNetRef;

        const self = this;

        this._onScroll = function () {
            if (self._suppress) return;
            const now = Date.now();
            if (now - self._lastCheck < 60) return;
            self._lastCheck = now;
            self._update();
        };
        window.addEventListener('scroll', this._onScroll, { passive: true });
        window.addEventListener('resize', this._onScroll, { passive: true });

        // Force a final check once scrolling settles so the last position is
        // never missed by the throttle above.
        this._onScrollEnd = function () {
            if (self._suppress) return;
            self._lastCheck = 0;
            self._update();
        };
        window.addEventListener('scrollend', this._onScrollEnd);

        this._sections = this._readSections();
        this._active = null;
        this._observe();
        this._update();

        // Blazor may not have attached the category sections to the DOM yet
        // when the interactive component first renders — retry briefly.
        if (!this._sections.length) {
            let tries = 0;
            this._retryTimer = setInterval(function () {
                self._sections = self._readSections();
                if (self._sections.length) {
                    clearInterval(self._retryTimer);
                    self._retryTimer = 0;
                    self._active = null;
                    self._observe();
                    self._update();
                } else if (++tries >= 20) {
                    clearInterval(self._retryTimer);
                    self._retryTimer = 0;
                }
            }, 100);
        }
    },

    // Called when the customer clicks a category tab. The spy is paused for the
    // duration of the programmatic scroll because a Blazor re-render (to update
    // the highlight) mid-animation makes Chrome cancel the smooth scroll.
    scrollTo: function (id) {
        const el = document.getElementById(id);
        if (!el) return;

        const self = this;
        const token = ++this._scrollToken;

        this._suppress = true;
        if (this._scrollTimer) clearTimeout(this._scrollTimer);
        if (this._finishHandler) window.removeEventListener('scrollend', this._finishHandler);

        const finish = function () {
            if (self._scrollToken !== token) return;
            window.removeEventListener('scrollend', finish);
            if (self._finishHandler === finish) self._finishHandler = null;
            if (self._scrollTimer) {
                clearTimeout(self._scrollTimer);
                self._scrollTimer = 0;
            }
            self._suppress = false;
            self._active = null; // resync the highlight with the real position
            self._update();
        };

        this._finishHandler = finish;
        window.addEventListener('scrollend', finish);
        this._scrollTimer = setTimeout(finish, 3000);

        el.scrollIntoView({ behavior: 'smooth', block: 'start' });
    },

    _readSections: function () {
        return Array.prototype.map.call(
            document.querySelectorAll('[id^="cat-"]'),
            function (el) {
                const m = /^cat-(\d+)$/.exec(el.id);
                return { el: el, categoryId: m ? parseInt(m[1], 10) : -1 };
            });
    },

    _observe: function () {
        if (this._observer) this._observer.disconnect();
        if (typeof IntersectionObserver === 'undefined') return;

        const self = this;
        this._observer = new IntersectionObserver(function () { self._update(); }, {
            rootMargin: '-160px 0px -60% 0px',
            threshold: [0, 0.01]
        });
        this._sections.forEach(function (s) { self._observer.observe(s.el); });
    },

    _update: function () {
        if (!this._sections.length || this._suppress) return;

        // Must match the CSS scroll-margin-top so a clicked section counts as
        // active as soon as its heading clears the sticky category bar.
        const threshold = 160;
        const atBottom = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 2;

        let active = this._sections[0].categoryId;
        if (atBottom) {
            active = this._sections[this._sections.length - 1].categoryId;
        } else {
            for (let i = 0; i < this._sections.length; i++) {
                const rect = this._sections[i].el.getBoundingClientRect();
                if (rect.top <= threshold) active = this._sections[i].categoryId;
                else break;
            }
        }

        if (active === this._active) return;
        this._active = active;

        if (this._ref) {
            this._ref.invokeMethodAsync('SetActiveCategoryFromScroll', active).catch(function () { });
        }
    },

    dispose: function () {
        if (this._onScroll) {
            window.removeEventListener('scroll', this._onScroll);
            window.removeEventListener('resize', this._onScroll);
        }
        if (this._onScrollEnd) window.removeEventListener('scrollend', this._onScrollEnd);
        if (this._raf) cancelAnimationFrame(this._raf);
        if (this._retryTimer) clearInterval(this._retryTimer);
        if (this._scrollTimer) clearTimeout(this._scrollTimer);
        if (this._finishHandler) window.removeEventListener('scrollend', this._finishHandler);
        if (this._observer) this._observer.disconnect();
        this._ref = null;
        this._sections = [];
        this._active = null;
        this._observer = null;
        this._onScroll = null;
        this._onScrollEnd = null;
        this._raf = 0;
        this._retryTimer = 0;
        this._scrollToken = 0;
        this._scrollTimer = 0;
        this._finishHandler = null;
        this._suppress = false;
        this._lastCheck = 0;
    }
};

// Keeps the active category chip visible inside the horizontally scrolling rail.
window.rmsCenterCategoryChip = function () {
    const track = document.getElementById('rms-cat-track');
    if (!track) return;
    const chip = track.querySelector('.rms-cat-chip.active');
    if (!chip) return;
    const target = chip.offsetLeft - (track.clientWidth - chip.offsetWidth) / 2;
    track.scrollTo({ left: Math.max(0, target), behavior: 'smooth' });
};

// Opens the floating customer support popup without leaving the current page.
window.rmsOpenSupportChat = function () {
    let tries = 0;
    const attempt = function () {
        const fab = document.querySelector('.cw-fab');
        if (!fab) {
            if (++tries < 20) setTimeout(attempt, 150);
            return;
        }
        if (!document.querySelector('.cw-panel')) fab.click();
    };
    attempt();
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

// Shows a soft fade on the right edge of the delivery board's dispatch table while
// there are still columns off-screen, so a scrolled-off column never looks clipped.
window.rmsDispatchOverflow = {
    sync: function () {
        document.querySelectorAll('.dvb-section--dispatch').forEach(function (section) {
            const wrap = section.querySelector('.dvb-table-wrap');
            if (!wrap) { section.classList.remove('dvb-has-overflow'); return; }
            const more = wrap.scrollWidth - wrap.clientWidth;
            section.classList.toggle('dvb-has-overflow', more > 4);
        });
    },
    init: function () {
        this.sync();
        // Delegated so it survives the board's 10-second auto-refresh re-render.
        if (!this._bound) {
            this._bound = true;
            document.addEventListener('scroll', function (e) {
                if (e.target && e.target.classList &&
                    e.target.classList.contains('dvb-table-wrap')) {
                    window.rmsDispatchOverflow.sync();
                }
            }, true);
            window.addEventListener('resize', function () { window.rmsDispatchOverflow.sync(); });
        }
    }
};

// AI analysis chat: keep the newest answer visible after each reply.
window.rmsAiScroll = function (id) {
    var el = document.getElementById(id);
    if (el) el.scrollTop = el.scrollHeight;
};
