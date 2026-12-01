// Catalog page: product modal, size picker, similar perfumes, favorites, search, filters and sorting.
(function () {
	const modal = document.getElementById('perfume-modal');
	if (!modal) {
		return;
	}

	const panel = modal.querySelector('.perfume-modal-panel');
	const content = modal.querySelector('.perfume-modal-content');
	const closeFallbackDelayMs = 400;
	const perfumeHashPattern = /^#perfume-(\d+)$/;
	let lastTrigger = null;
	let isClosing = false;
	let restoreFocus = true;

	// ---------- Modal ----------
	function openModal(trigger) {
		const perfumeId = trigger.dataset.perfumeId;
		const template = document.getElementById(`perfume-detail-${perfumeId}`);
		if (!template) {
			return;
		}

		const card = trigger.closest('.perfume-card') || trigger;
		lastTrigger = trigger;
		isClosing = false;
		renderDetail(template);
		modal.classList.remove('is-closing');
		modal.hidden = false;
		document.body.classList.add('perfume-modal-open');

		// Inflate the panel from the clicked card position.
		const cardRect = card.getBoundingClientRect();
		const originX = cardRect.left + cardRect.width / 2 - panel.offsetLeft;
		const originY = cardRect.top + cardRect.height / 2 - panel.offsetTop;
		panel.style.setProperty('--balloon-origin-x', `${originX}px`);
		panel.style.setProperty('--balloon-origin-y', `${originY}px`);

		panel.focus();
	}

	function renderDetail(template) {
		content.replaceChildren(template.content.cloneNode(true));
		favorites.syncButtons(content);
		const checked = content.querySelector('[data-size-option]:checked');
		if (checked) {
			applySize(checked);
		}
	}

	function switchDetail(perfumeId) {
		const template = document.getElementById(`perfume-detail-${perfumeId}`);
		if (!template) {
			return;
		}

		renderDetail(template);
		panel.scrollTo({ top: 0, behavior: 'smooth' });
		const cardTrigger = document.querySelector(`.perfume-card-open[data-perfume-id="${perfumeId}"]`);
		if (cardTrigger) {
			lastTrigger = cardTrigger;
		}
	}

	function finishClose() {
		if (!isClosing) {
			return;
		}

		isClosing = false;
		modal.hidden = true;
		modal.classList.remove('is-closing');
		content.replaceChildren();
		document.body.classList.remove('perfume-modal-open');

		if (lastTrigger && restoreFocus) {
			lastTrigger.focus();
		}

		restoreFocus = true;
		clearPerfumeHash();
		document.dispatchEvent(new CustomEvent('perfume-modal:closed'));
	}

	function closeModal() {
		if (modal.hidden || isClosing) {
			return;
		}

		isClosing = true;
		modal.classList.add('is-closing');
		setTimeout(finishClose, closeFallbackDelayMs);
	}

	function showGalleryImage(thumb) {
		const imageKey = thumb.dataset.galleryThumb;

		content.querySelectorAll('[data-gallery-image]').forEach(function (image) {
			image.classList.toggle('is-active', image.dataset.galleryImage === imageKey);
		});

		content.querySelectorAll('[data-gallery-thumb]').forEach(function (button) {
			const isActive = button === thumb;
			button.classList.toggle('is-active', isActive);
			button.setAttribute('aria-pressed', String(isActive));
		});
	}

	// ---------- Size picker ----------
	function applySize(option) {
		const priceText = content.querySelector('[data-size-price-text]');
		const stockText = content.querySelector('[data-size-stock-text]');
		const addButton = content.querySelector('.perfume-detail-actions [data-cart-add]');

		if (priceText) {
			priceText.textContent = option.dataset.sizePriceDisplay;
		}

		if (stockText) {
			stockText.textContent = option.dataset.sizeStockLabel;
			stockText.className = `perfume-stock is-${option.dataset.sizeStockState}`;
		}

		if (addButton) {
			addButton.dataset.cartSize = option.value;
			addButton.dataset.cartPrice = option.dataset.sizePrice;
			addButton.dataset.cartStock = option.dataset.sizeStock;
			addButton.disabled = Number(option.dataset.sizeStock) <= 0;
		}
	}

	// ---------- Favorites ----------
	const favorites = (function () {
		const storageKey = 'dayfragrancias-favorites';
		const legacyStorageKey = 'dayfragancias-favorites';
		let ids = load();

		function load() {
			try {
				migrateLegacyKey();
				const stored = JSON.parse(localStorage.getItem(storageKey) || '[]');
				return new Set(Array.isArray(stored) ? stored.map(String) : []);
			} catch {
				return new Set();
			}
		}

		function migrateLegacyKey() {
			const legacy = localStorage.getItem(legacyStorageKey);
			if (legacy === null) {
				return;
			}

			if (localStorage.getItem(storageKey) === null) {
				localStorage.setItem(storageKey, legacy);
			}

			localStorage.removeItem(legacyStorageKey);
		}

		function save() {
			try {
				localStorage.setItem(storageKey, JSON.stringify([...ids]));
			} catch {
				// Storage unavailable; favorites keep working for this page.
			}
		}

		function syncButtons(root) {
			root.querySelectorAll('[data-favorite-toggle]').forEach(function (button) {
				const isFavorite = ids.has(button.dataset.favoriteId);
				button.classList.toggle('is-favorite', isFavorite);
				button.setAttribute('aria-pressed', String(isFavorite));
				button.title = isFavorite ? 'Remover dos favoritos' : 'Favoritar';
			});
		}

		function toggle(id) {
			if (ids.has(id)) {
				ids.delete(id);
			} else {
				ids.add(id);
			}

			save();
			syncButtons(document);
			document.dispatchEvent(new CustomEvent('favorites:changed'));
		}

		window.addEventListener('storage', function (event) {
			if (event.key === storageKey) {
				ids = load();
				syncButtons(document);
				document.dispatchEvent(new CustomEvent('favorites:changed'));
			}
		});

		return {
			has: (id) => ids.has(id),
			count: () => ids.size,
			toggle,
			syncButtons
		};
	})();

	// ---------- Search, filters and sorting ----------
	const filters = (function () {
		const toolbar = document.querySelector('[data-catalog-toolbar]');
		const grid = document.querySelector('[data-catalog-grid]');
		if (!toolbar || !grid) {
			return { apply: function () { } };
		}

		const searchInput = toolbar.querySelector('[data-filter-search]');
		const brandSelect = toolbar.querySelector('[data-filter-brand]');
		const familySelect = toolbar.querySelector('[data-filter-family]');
		const sortSelect = toolbar.querySelector('[data-filter-sort]');
		const availableCheck = toolbar.querySelector('[data-filter-available]');
		const favoritesToggle = toolbar.querySelector('[data-filter-favorites]');
		const favoritesCount = toolbar.querySelector('[data-favorites-count]');
		const filtersToggle = toolbar.querySelector('[data-filters-toggle]');
		const filtersCount = toolbar.querySelector('[data-filters-count]');
		const countLabel = document.querySelector('[data-catalog-count]');
		const emptyState = document.querySelector('[data-catalog-empty]');
		const resetButtons = document.querySelectorAll('[data-filter-reset]');
		const items = Array.from(grid.querySelectorAll('[data-catalog-item]'));
		const searchDebounceMs = 150;
		let onlyFavorites = false;
		let searchTimer = 0;

		function normalize(value) {
			return (value || '')
				.normalize('NFD')
				.replace(/[\u0300-\u036f]/g, '')
				.toLowerCase()
				.trim();
		}

		items.forEach(function (item) {
			item.searchIndex = normalize(item.dataset.search);
			item.familyIndex = normalize(item.dataset.family);
		});

		function matches(item, terms, brand, family) {
			if (brand && item.dataset.brand !== brand) {
				return false;
			}

			if (family && !item.familyIndex.includes(family)) {
				return false;
			}

			if (availableCheck.checked && item.dataset.available !== 'true') {
				return false;
			}

			if (onlyFavorites && !favorites.has(item.dataset.id)) {
				return false;
			}

			return terms.every((term) => item.searchIndex.includes(term));
		}

		function compare(sort) {
			const byName = (a, b) => a.dataset.name.localeCompare(b.dataset.name, 'pt-BR');
			const byPrice = (a, b) => Number(a.dataset.price) - Number(b.dataset.price);
			const byOrder = (a, b) => Number(a.dataset.order) - Number(b.dataset.order);
			const soldOutLast = (a, b) => (a.dataset.available === 'true' ? 0 : 1) - (b.dataset.available === 'true' ? 0 : 1);

			switch (sort) {
				case 'price-asc':
					return (a, b) => soldOutLast(a, b) || byPrice(a, b) || byName(a, b);
				case 'price-desc':
					return (a, b) => soldOutLast(a, b) || byPrice(b, a) || byName(a, b);
				case 'name-asc':
					return byName;
				case 'name-desc':
					return (a, b) => byName(b, a);
				default:
					return byOrder;
			}
		}

		function isFiltered() {
			return Boolean(searchInput.value.trim() || brandSelect.value || familySelect.value
				|| availableCheck.checked || onlyFavorites || sortSelect.value !== 'relevance');
		}

		function activeFilterCount() {
			return [brandSelect.value, familySelect.value, availableCheck.checked, onlyFavorites, sortSelect.value !== 'relevance']
				.filter(Boolean).length;
		}

		function setFiltersOpen(open) {
			toolbar.classList.toggle('is-filters-open', open);
			filtersToggle.setAttribute('aria-expanded', String(open));
		}

		function apply() {
			const terms = normalize(searchInput.value).split(/\s+/).filter(Boolean);
			const brand = brandSelect.value;
			const family = normalize(familySelect.value);
			let visible = 0;

			items.forEach(function (item) {
				const show = matches(item, terms, brand, family);
				item.hidden = !show;
				if (show) {
					visible += 1;
				}
			});

			grid.append(...items.slice().sort(compare(sortSelect.value)));

			countLabel.textContent = visible === 1 ? '1 perfume' : `${visible} perfumes`;
			emptyState.hidden = visible > 0;
			resetButtons.forEach((button) => { button.hidden = !isFiltered(); });
			emptyState.querySelector('[data-filter-reset]').hidden = false;

			const total = favorites.count();
			favoritesCount.textContent = total;
			favoritesCount.hidden = total === 0;

			const active = activeFilterCount();
			filtersCount.textContent = active;
			filtersCount.hidden = active === 0;
		}

		function reset() {
			searchInput.value = '';
			brandSelect.value = '';
			familySelect.value = '';
			sortSelect.value = 'relevance';
			availableCheck.checked = false;
			setOnlyFavorites(false);
			apply();
		}

		function setOnlyFavorites(value) {
			onlyFavorites = value;
			favoritesToggle.classList.toggle('is-active', value);
			favoritesToggle.setAttribute('aria-pressed', String(value));
		}

		searchInput.addEventListener('input', function () {
			window.clearTimeout(searchTimer);
			searchTimer = window.setTimeout(apply, searchDebounceMs);
		});
		[brandSelect, familySelect, sortSelect, availableCheck].forEach((control) => control.addEventListener('change', apply));
		favoritesToggle.addEventListener('click', function () {
			setOnlyFavorites(!onlyFavorites);
			apply();
		});
		resetButtons.forEach((button) => button.addEventListener('click', reset));
		filtersToggle.addEventListener('click', function () {
			setFiltersOpen(!toolbar.classList.contains('is-filters-open'));
		});
		document.addEventListener('favorites:changed', apply);

		apply();
		return { apply };
	})();

	// ---------- Events ----------
	document.addEventListener('click', function (event) {
		const favoriteButton = event.target.closest('[data-favorite-toggle]');
		if (favoriteButton) {
			event.preventDefault();
			favorites.toggle(favoriteButton.dataset.favoriteId);
			return;
		}

		const openTrigger = event.target.closest('[data-perfume-open]');
		if (openTrigger && !modal.contains(openTrigger)) {
			openModal(openTrigger);
		}
	});

	content.addEventListener('click', function (event) {
		const thumb = event.target.closest('[data-gallery-thumb]');
		if (thumb) {
			showGalleryImage(thumb);
			return;
		}

		const similar = event.target.closest('[data-perfume-switch]');
		if (similar) {
			switchDetail(similar.dataset.perfumeSwitch);
		}
	});

	content.addEventListener('change', function (event) {
		if (event.target.matches('[data-size-option]')) {
			applySize(event.target);
		}
	});

	modal.querySelectorAll('[data-modal-close]').forEach(function (element) {
		element.addEventListener('click', closeModal);
	});

	panel.addEventListener('animationend', function (event) {
		if (event.target === panel && modal.classList.contains('is-closing')) {
			finishClose();
		}
	});

	document.addEventListener('cart:item-added', function () {
		if (modal.hidden) {
			return;
		}

		restoreFocus = false;
		closeModal();
	});

	document.addEventListener('keydown', function (event) {
		if (event.key === 'Escape') {
			closeModal();
		}
	});

	function clearPerfumeHash() {
		if (perfumeHashPattern.test(window.location.hash)) {
			history.replaceState(null, '', window.location.pathname + window.location.search);
		}
	}

	function openFromHash() {
		const match = window.location.hash.match(perfumeHashPattern);
		if (!match) {
			return;
		}

		const trigger = document.querySelector(`.perfume-card-open[data-perfume-id="${match[1]}"]`);
		if (!trigger) {
			clearPerfumeHash();
			return;
		}

		trigger.scrollIntoView({ block: 'center' });
		openModal(trigger);
	}

	favorites.syncButtons(document);
	openFromHash();
})();
