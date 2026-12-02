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
	function openModal(trigger, perfumeId = trigger.dataset.perfumeId) {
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
		panel.scrollTop = 0;

		// Inflate the panel from the clicked card position.
		const cardRect = card.getBoundingClientRect();
		const originX = cardRect.left + cardRect.width / 2 - panel.offsetLeft;
		const originY = cardRect.top + cardRect.height / 2 - panel.offsetTop;
		panel.style.setProperty('--balloon-origin-x', `${originX}px`);
		panel.style.setProperty('--balloon-origin-y', `${originY}px`);

		panel.focus({ preventScroll: true });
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
			return false;
		}

		renderDetail(template);
		panel.scrollTo({ top: 0, behavior: 'instant' });
		const cardTrigger = document.querySelector(`.perfume-card-open[data-perfume-id="${perfumeId}"]`);
		if (cardTrigger) {
			lastTrigger = cardTrigger;
		}

		return true;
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
		const groups = Array.from(toolbar.querySelectorAll('[data-filter-group]'));
		const compositeCheck = toolbar.querySelector('[data-filter-composite]');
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
		const filtersOpenStorageKey = 'dayfragrancias-filters-open';
		let onlyFavorites = false;
		let searchTimer = 0;

		function normalize(value) {
			return (value || '')
				.normalize('NFD')
				.replace(/[\u0300-\u036f]/g, '')
				.toLowerCase()
				.trim();
		}

		function tokens(value, separator) {
			return new Set((value || '').split(separator).map(normalize).filter(Boolean));
		}

		items.forEach(function (item) {
			item.searchIndex = normalize(item.dataset.search);
			item.filterTokens = {
				brand: tokens(item.dataset.brand, '|'),
				family: tokens(item.dataset.family, '/'),
				occasion: tokens(item.dataset.occasions, '|')
			};
		});

		function checkedOptions(group) {
			return Array.from(group.querySelectorAll('[data-filter-option]:checked'));
		}

		function selectedValues() {
			const selected = {};
			groups.forEach(function (group) {
				selected[group.dataset.filterGroup] = checkedOptions(group).map((option) => normalize(option.value));
			});
			return selected;
		}

		// Composite: at least one of the chosen characteristics, across every group.
		// Simple: every chosen characteristic; brands are always OR because a perfume has a single brand.
		function matchesCharacteristics(item, selected) {
			const entries = Object.entries(selected).filter(([, values]) => values.length > 0);
			if (entries.length === 0) {
				return true;
			}

			if (compositeCheck.checked) {
				return entries.some(([key, values]) => values.some((value) => item.filterTokens[key].has(value)));
			}

			return entries.every(([key, values]) => key === 'brand'
				? values.some((value) => item.filterTokens[key].has(value))
				: values.every((value) => item.filterTokens[key].has(value)));
		}

		function matches(item, terms, selected) {
			if (!matchesCharacteristics(item, selected)) {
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

		function selectedOptionCount() {
			return groups.reduce((total, group) => total + checkedOptions(group).length, 0);
		}

		function isFiltered() {
			return Boolean(searchInput.value.trim() || selectedOptionCount() > 0 || compositeCheck.checked
				|| availableCheck.checked || onlyFavorites || sortSelect.value !== 'relevance');
		}

		function activeFilterCount() {
			return selectedOptionCount()
				+ [availableCheck.checked, onlyFavorites, sortSelect.value !== 'relevance'].filter(Boolean).length;
		}

		function updateGroupLabel(group) {
			const label = group.querySelector('[data-multiselect-label]');
			const checked = checkedOptions(group);
			group.classList.toggle('has-selection', checked.length > 0);
			if (checked.length === 0) {
				label.textContent = label.dataset.emptyLabel;
			} else if (checked.length === 1) {
				label.textContent = checked[0].value;
			} else {
				label.textContent = `${checked.length} ${label.dataset.pluralLabel}`;
			}
		}

		function closeGroups(except) {
			groups.forEach(function (group) {
				if (group !== except) {
					group.open = false;
				}
			});
		}

		// Opens the panel toward the left when it would go past the right edge of the screen.
		function alignPanel(group) {
			const panel = group.querySelector('.catalog-multiselect-panel');
			group.classList.remove('is-align-end');
			if (panel && panel.getBoundingClientRect().right > document.documentElement.clientWidth) {
				group.classList.add('is-align-end');
			}
		}

		function setFiltersOpen(open) {
			toolbar.classList.toggle('is-filters-open', open);
			filtersToggle.setAttribute('aria-expanded', String(open));
			if (!open) {
				closeGroups(null);
			}
		}

		// Last choice wins; without one, filters start open except on phones.
		function initialFiltersOpen() {
			try {
				const stored = localStorage.getItem(filtersOpenStorageKey);
				if (stored !== null) {
					return stored === 'true';
				}
			} catch {
				// Storage unavailable; fall back to the default.
			}

			return !window.matchMedia('(max-width: 767.98px)').matches;
		}

		function saveFiltersOpen(open) {
			try {
				localStorage.setItem(filtersOpenStorageKey, String(open));
			} catch {
				// Storage unavailable; the choice lasts for this page only.
			}
		}

		function apply() {
			const terms = normalize(searchInput.value).split(/\s+/).filter(Boolean);
			const selected = selectedValues();
			let visible = 0;

			groups.forEach(updateGroupLabel);
			items.forEach(function (item) {
				const show = matches(item, terms, selected);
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
			groups.forEach(function (group) {
				group.querySelectorAll('[data-filter-option]').forEach((option) => { option.checked = false; });
				group.open = false;
			});
			compositeCheck.checked = false;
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
		[compositeCheck, sortSelect, availableCheck].forEach((control) => control.addEventListener('change', apply));
		groups.forEach(function (group) {
			group.addEventListener('change', apply);
			group.addEventListener('toggle', function () {
				if (group.open) {
					closeGroups(group);
					alignPanel(group);
				}
			});
		});
		document.addEventListener('click', function (event) {
			if (!event.target.closest('[data-filter-group]')) {
				closeGroups(null);
			}
		});
		document.addEventListener('keydown', function (event) {
			const openGroup = groups.find((group) => group.open);
			if (event.key === 'Escape' && openGroup) {
				openGroup.open = false;
				openGroup.querySelector('summary').focus();
			}
		});
		favoritesToggle.addEventListener('click', function () {
			setOnlyFavorites(!onlyFavorites);
			apply();
		});
		resetButtons.forEach((button) => button.addEventListener('click', reset));
		filtersToggle.addEventListener('click', function () {
			const open = !toolbar.classList.contains('is-filters-open');
			setFiltersOpen(open);
			saveFiltersOpen(open);
		});
		document.addEventListener('favorites:changed', apply);

		setFiltersOpen(initialFiltersOpen());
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

	// Small API used by page add-ons such as the seller presentation queue.
	window.DayCatalog = {
		panel,
		content,
		open: (perfumeId, origin) => openModal(origin || document.body, String(perfumeId)),
		show: (perfumeId) => switchDetail(String(perfumeId)),
		close: closeModal,
		isOpen: () => !modal.hidden && !isClosing
	};
})();

// Floating Masculino/Feminino switch: shown once the page title has scrolled out of view.
(function () {
	const genderSwitch = document.querySelector('[data-gender-switch]');
	const hero = document.querySelector('[data-gender-switch-anchor], .catalog-hero');
	if (!genderSwitch || !hero) {
		return;
	}

	if (!('IntersectionObserver' in window)) {
		genderSwitch.classList.add('is-visible');
		return;
	}

	new IntersectionObserver(function (entries) {
		genderSwitch.classList.toggle('is-visible', !entries[0].isIntersecting);
	}).observe(hero);
})();
