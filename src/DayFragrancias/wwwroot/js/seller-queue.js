// Seller presentation queue: long-press multi-select, floating editable queue and a swipeable queue viewer.
(function () {
	const dataElement = document.getElementById('seller-queue-data');
	const grid = document.querySelector('[data-catalog-grid]');
	const catalog = window.DayCatalog;
	if (!dataElement || !grid || !catalog) {
		return;
	}

	const storageKey = 'dayfragrancias-seller-queue';
	const longPressMs = 1000;
	const pressFeedbackDelayMs = 150;
	const moveTolerancePx = 10;
	const reorderHoldMs = 250;
	const clickSuppressMs = 450;
	const clearConfirmMs = 3000;
	const swipeDistanceRatio = 0.2;
	const swipeVelocity = 0.45;
	const edgeResistance = 0.3;
	const slideDurationMs = 420;
	const slideGapPx = 24;
	const themeVariables = ['--sf-text', '--sf-muted', '--sf-accent', '--sf-accent-2', '--sf-card-bg', '--sf-card-border', '--sf-card-shadow', '--sf-card-shadow-hover', '--sf-chip-bg', '--sf-chip-text', '--sf-panel-bg', '--sf-panel-image-bg', '--bs-secondary-color'];
	const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
	const themes = ['theme-male', 'theme-female'];

	const perfumes = new Map(JSON.parse(dataElement.textContent).map((item) => [String(item.id), item]));
	const body = document.body;
	const pageTheme = themes.find((theme) => body.classList.contains(theme)) || '';
	const panel = catalog.panel;

	const selectBar = document.querySelector('[data-select-bar]');
	const selectCount = selectBar.querySelector('[data-select-count]');
	const selectAdd = selectBar.querySelector('[data-select-add]');
	const selectCancel = selectBar.querySelector('[data-select-cancel]');

	const fab = document.querySelector('[data-queue-toggle]');
	const fabCount = fab.querySelector('[data-queue-count]');
	const drawer = document.querySelector('[data-queue-drawer]');
	const list = drawer.querySelector('[data-queue-list]');
	const emptyText = drawer.querySelector('[data-queue-empty]');
	const subtitle = drawer.querySelector('[data-queue-subtitle]');
	const clearButton = drawer.querySelector('[data-queue-clear]');
	const playButton = drawer.querySelector('[data-queue-play]');
	const drawerClose = drawer.querySelector('[data-queue-close]');

	const nav = document.querySelector('[data-queue-nav]');
	const navToggle = nav.querySelector('[data-queue-nav-toggle]');
	const navThumb = nav.querySelector('[data-queue-nav-thumb]');
	const navPos = nav.querySelector('[data-queue-nav-pos]');
	const navProgress = nav.querySelector('[data-queue-nav-progress]');
	const navList = nav.querySelector('[data-queue-nav-list]');
	const navExit = nav.querySelector('[data-queue-exit]');

	const checkIcon = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12.5l4.5 4.5L19 7.5"></path></svg>';
	const removeIcon = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"></path></svg>';
	const gripIcon = '<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><circle cx="9" cy="6" r="1.6"></circle><circle cx="15" cy="6" r="1.6"></circle><circle cx="9" cy="12" r="1.6"></circle><circle cx="15" cy="12" r="1.6"></circle><circle cx="9" cy="18" r="1.6"></circle><circle cx="15" cy="18" r="1.6"></circle></svg>';

	let queue = load();
	let selecting = false;
	const selected = new Set();
	let suppressClicksUntil = 0;
	let clearConfirmTimer = 0;

	// ---------- Helpers ----------
	function load() {
		try {
			const stored = JSON.parse(localStorage.getItem(storageKey) || '[]');
			return Array.isArray(stored) ? [...new Set(stored.map(String))].filter((id) => perfumes.has(id)) : [];
		} catch {
			return [];
		}
	}

	function save() {
		try {
			localStorage.setItem(storageKey, JSON.stringify(queue));
		} catch {
			// Storage full or blocked: the queue still works for this page view.
		}
	}

	function cardId(card) {
		const opener = card.querySelector('[data-perfume-open]');
		return opener ? opener.dataset.perfumeId : '';
	}

	function gridCards() {
		return grid.querySelectorAll('.perfume-card');
	}

	function vibrate(ms) {
		if (navigator.vibrate) {
			try {
				navigator.vibrate(ms);
			} catch {
				// Vibration is optional feedback.
			}
		}
	}

	function suppressClicks() {
		suppressClicksUntil = performance.now() + clickSuppressMs;
	}

	function genderLabel(item) {
		return item.theme === 'theme-female' ? 'Feminino' : 'Masculino';
	}

	function applyTheme(theme) {
		if (!theme) {
			return;
		}

		themes.forEach((name) => body.classList.toggle(name, name === theme));
	}

	// ---------- Long press and selection mode ----------
	let press = null;

	function cancelPress() {
		if (!press) {
			return;
		}

		clearTimeout(press.timer);
		clearTimeout(press.feedbackTimer);
		press.card.classList.remove('is-pressing');
		press = null;
	}

	function endPress() {
		if (press && press.fired) {
			suppressClicks();
		}

		cancelPress();
	}

	function firePress() {
		if (!press) {
			return;
		}

		press.fired = true;
		press.card.classList.remove('is-pressing');
		if (!selecting) {
			enterSelection();
		}

		setSelected(cardId(press.card), true);
		vibrate(30);
	}

	function movedTooFar(x, y) {
		return press && !press.fired && Math.hypot(x - press.x, y - press.y) > moveTolerancePx;
	}

	grid.addEventListener('pointerdown', function (event) {
		const card = event.target.closest('.perfume-card');
		if (!card || (event.pointerType === 'mouse' && event.button !== 0)) {
			return;
		}

		cancelPress();
		press = {
			card,
			x: event.clientX,
			y: event.clientY,
			fired: false,
			feedbackTimer: setTimeout(() => card.classList.add('is-pressing'), pressFeedbackDelayMs),
			timer: setTimeout(firePress, longPressMs)
		};
	});

	grid.addEventListener('pointermove', function (event) {
		if (movedTooFar(event.clientX, event.clientY)) {
			cancelPress();
		}
	}, { passive: true });

	grid.addEventListener('touchmove', function (event) {
		const touch = event.touches[0];
		if (touch && movedTooFar(touch.clientX, touch.clientY)) {
			cancelPress();
		}
	}, { passive: true });

	grid.addEventListener('pointerup', endPress);
	grid.addEventListener('touchend', endPress, { passive: true });
	grid.addEventListener('touchcancel', endPress, { passive: true });
	grid.addEventListener('pointercancel', function (event) {
		// Touch browsers may cancel the pointer during a still long press; scrolling is handled below.
		if (event.pointerType !== 'touch') {
			endPress();
		}
	});

	window.addEventListener('scroll', function () {
		if (press && !press.fired) {
			cancelPress();
		}
	}, { passive: true, capture: true });

	grid.addEventListener('contextmenu', function (event) {
		if (event.target.closest('.perfume-card')) {
			event.preventDefault();
		}
	});

	function enterSelection() {
		selecting = true;
		body.classList.add('queue-selecting');
		closeDrawer();
		updateSelection();
	}

	function exitSelection() {
		if (!selecting) {
			return;
		}

		selecting = false;
		selected.clear();
		body.classList.remove('queue-selecting');
		updateSelection();
	}

	function setSelected(id, isSelected) {
		if (!id) {
			return;
		}

		if (isSelected) {
			selected.add(id);
		} else {
			selected.delete(id);
		}

		updateSelection();
	}

	function updateSelection() {
		gridCards().forEach(function (card) {
			const isSelected = selected.has(cardId(card));
			card.classList.toggle('is-queue-selected', isSelected);
			const opener = card.querySelector('[data-perfume-open]');
			if (opener) {
				if (selecting) {
					opener.setAttribute('aria-pressed', String(isSelected));
				} else {
					opener.removeAttribute('aria-pressed');
				}
			}
		});

		selectCount.textContent = selected.size === 1 ? '1 selecionado' : `${selected.size} selecionados`;
		selectAdd.disabled = selected.size === 0;
	}

	// Capture phase: runs before the catalog handlers, so taps can select instead of opening the product.
	document.addEventListener('click', function (event) {
		if (performance.now() < suppressClicksUntil) {
			event.preventDefault();
			event.stopPropagation();
			return;
		}

		if (!selecting) {
			return;
		}

		const card = event.target.closest('.perfume-card');
		if (!card || !grid.contains(card)) {
			return;
		}

		event.preventDefault();
		event.stopPropagation();
		const id = cardId(card);
		setSelected(id, !selected.has(id));
		if (selected.size === 0) {
			exitSelection();
		}
	}, true);

	selectCancel.addEventListener('click', exitSelection);

	selectAdd.addEventListener('click', function () {
		const added = [...selected].filter((id) => !queue.includes(id));
		queue = queue.concat(added);
		save();
		exitSelection();
		renderQueue();
		bumpFab();
		openDrawer();
	});

	gridCards().forEach(function (card) {
		const check = document.createElement('span');
		check.className = 'seller-select-check';
		check.setAttribute('aria-hidden', 'true');
		check.innerHTML = checkIcon;
		card.appendChild(check);
		card.querySelectorAll('img').forEach((image) => { image.draggable = false; });
	});

	// ---------- Queue drawer ----------
	function openDrawer() {
		drawer.classList.add('is-open');
		body.classList.add('queue-drawer-open');
		fab.setAttribute('aria-expanded', 'true');
	}

	function closeDrawer() {
		drawer.classList.remove('is-open');
		body.classList.remove('queue-drawer-open');
		fab.setAttribute('aria-expanded', 'false');
		resetClearConfirm();
	}

	function bumpFab() {
		fabCount.classList.remove('is-bumped');
		void fabCount.offsetWidth;
		fabCount.classList.add('is-bumped');
	}

	function buildQueueItem(id, index) {
		const item = perfumes.get(id);
		const row = document.createElement('li');
		row.className = 'seller-queue-item';
		row.dataset.id = id;

		const positionLabel = document.createElement('span');
		positionLabel.className = 'seller-queue-item-pos';
		positionLabel.textContent = String(index + 1);

		const image = document.createElement('img');
		image.className = 'seller-queue-item-img';
		image.src = item.image;
		image.alt = '';
		image.draggable = false;

		const text = document.createElement('span');
		text.className = 'seller-queue-item-text';
		if (item.brand) {
			const brand = document.createElement('span');
			brand.className = 'seller-queue-item-brand';
			brand.textContent = item.brand;
			text.appendChild(brand);
		}

		const name = document.createElement('span');
		name.className = 'seller-queue-item-name';
		name.textContent = item.name;
		const gender = document.createElement('span');
		gender.className = 'seller-queue-item-gender';
		gender.textContent = genderLabel(item);
		text.append(name, gender);

		const remove = document.createElement('button');
		remove.type = 'button';
		remove.className = 'seller-queue-item-remove';
		remove.dataset.queueRemove = id;
		remove.setAttribute('aria-label', `Remover ${item.name} da fila`);
		remove.innerHTML = removeIcon;

		const handle = document.createElement('span');
		handle.className = 'seller-queue-item-handle';
		handle.dataset.queueHandle = '';
		handle.title = 'Arraste para reordenar';
		handle.innerHTML = gripIcon;

		row.append(positionLabel, image, text, remove, handle);
		return row;
	}

	function renderCardMarks() {
		gridCards().forEach(function (card) {
			const index = queue.indexOf(cardId(card));
			let mark = card.querySelector('.seller-queue-mark');
			if (index < 0) {
				if (mark) {
					mark.remove();
				}

				return;
			}

			if (!mark) {
				mark = document.createElement('span');
				mark.className = 'seller-queue-mark';
				mark.setAttribute('aria-hidden', 'true');
				(card.querySelector('.perfume-card-image') || card).appendChild(mark);
			}

			mark.textContent = `Fila ${index + 1}`;
		});
	}

	function renderQueue() {
		list.replaceChildren(...queue.map(buildQueueItem));
		const count = queue.length;
		emptyText.hidden = count > 0;
		list.hidden = count === 0;
		playButton.disabled = count === 0;
		clearButton.disabled = count === 0;
		fabCount.hidden = count === 0;
		fabCount.textContent = String(count);
		fab.setAttribute('aria-label', count > 0 ? `Fila de apresentação, ${count} produtos` : 'Fila de apresentação vazia');
		subtitle.textContent = count === 0
			? 'Nenhum produto na fila'
			: `${count === 1 ? '1 produto' : `${count} produtos`} · segure e arraste para reordenar`;
		renderCardMarks();
	}

	function resetClearConfirm() {
		clearTimeout(clearConfirmTimer);
		clearButton.classList.remove('is-confirming');
		clearButton.textContent = 'Limpar';
	}

	fab.addEventListener('click', function () {
		if (drawer.classList.contains('is-open')) {
			closeDrawer();
		} else {
			openDrawer();
		}
	});

	drawerClose.addEventListener('click', closeDrawer);

	clearButton.addEventListener('click', function () {
		if (!clearButton.classList.contains('is-confirming')) {
			clearButton.classList.add('is-confirming');
			clearButton.textContent = 'Confirmar';
			clearConfirmTimer = setTimeout(resetClearConfirm, clearConfirmMs);
			return;
		}

		resetClearConfirm();
		queue = [];
		save();
		renderQueue();
	});

	playButton.addEventListener('click', () => startViewing(0));

	list.addEventListener('click', function (event) {
		const remove = event.target.closest('[data-queue-remove]');
		if (remove) {
			queue = queue.filter((id) => id !== remove.dataset.queueRemove);
			save();
			renderQueue();
			return;
		}

		const row = event.target.closest('.seller-queue-item');
		if (row && !event.target.closest('[data-queue-handle]')) {
			startViewing(queue.indexOf(row.dataset.id));
		}
	});

	document.addEventListener('pointerdown', function (event) {
		if (drawer.classList.contains('is-open') && !drawer.contains(event.target) && !fab.contains(event.target)) {
			closeDrawer();
		}

		if (nav.classList.contains('is-expanded') && !nav.contains(event.target)) {
			setNavExpanded(false);
		}
	}, true);

	// ---------- Drag and drop reorder (hold an item, or grab the handle) ----------
	let sort = null;

	function beginSort() {
		if (!sort) {
			return;
		}

		const items = [...list.children];
		const index = items.indexOf(sort.item);
		const listRect = list.getBoundingClientRect();
		const scrollTop = list.scrollTop;
		const rects = items.map((element) => element.getBoundingClientRect());
		const gap = parseFloat(getComputedStyle(list).rowGap) || 0;

		Object.assign(sort, {
			active: true,
			items,
			index,
			target: index,
			startScroll: scrollTop,
			listRect,
			step: rects[index].height + gap,
			centers: rects.map((rect) => rect.top - listRect.top + scrollTop + rect.height / 2),
			minShift: rects[0].top - rects[index].top,
			maxShift: rects[rects.length - 1].top - rects[index].top
		});

		try {
			list.setPointerCapture(sort.pointerId);
		} catch {
			// Capture is best effort; moves inside the list still work.
		}

		sort.item.classList.add('is-dragging');
		list.classList.add('is-sorting');
		vibrate(15);
	}

	function moveSort(y) {
		const edge = 48;
		if (y < sort.listRect.top + edge) {
			list.scrollTop -= 10;
		} else if (y > sort.listRect.bottom - edge) {
			list.scrollTop += 10;
		}

		const raw = y - sort.startY + (list.scrollTop - sort.startScroll);
		const shift = Math.max(sort.minShift, Math.min(sort.maxShift, raw));
		sort.item.style.transform = `translateY(${shift}px) scale(1.02)`;

		const center = sort.centers[sort.index] + shift;
		let target = 0;
		sort.centers.forEach(function (value, i) {
			if (i !== sort.index && value < center) {
				target++;
			}
		});

		sort.items.forEach(function (element, i) {
			if (i === sort.index) {
				return;
			}

			let offset = 0;
			if (sort.index < target && i > sort.index && i <= target) {
				offset = -sort.step;
			} else if (target < sort.index && i >= target && i < sort.index) {
				offset = sort.step;
			}

			element.style.transform = offset ? `translateY(${offset}px)` : '';
		});

		sort.target = target;
	}

	function finishSort(commit) {
		if (!sort) {
			return;
		}

		clearTimeout(sort.timer);
		const finished = sort;
		sort = null;
		if (!finished.active) {
			return;
		}

		suppressClicks();
		list.classList.remove('is-sorting');
		if (commit && finished.target !== finished.index) {
			const [moved] = queue.splice(finished.index, 1);
			queue.splice(finished.target, 0, moved);
			save();
		}

		renderQueue();
	}

	list.addEventListener('pointerdown', function (event) {
		const item = event.target.closest('.seller-queue-item');
		if (!item || event.target.closest('[data-queue-remove]') || (event.pointerType === 'mouse' && event.button !== 0)) {
			return;
		}

		finishSort(false);
		sort = {
			item,
			pointerId: event.pointerId,
			startX: event.clientX,
			startY: event.clientY,
			active: false,
			timer: 0
		};

		if (event.target.closest('[data-queue-handle]')) {
			event.preventDefault();
			beginSort();
		} else {
			sort.timer = setTimeout(beginSort, reorderHoldMs);
		}
	});

	list.addEventListener('pointermove', function (event) {
		if (!sort || event.pointerId !== sort.pointerId) {
			return;
		}

		if (!sort.active) {
			if (Math.hypot(event.clientX - sort.startX, event.clientY - sort.startY) > moveTolerancePx) {
				finishSort(false);
			}

			return;
		}

		moveSort(event.clientY);
	});

	list.addEventListener('pointerup', () => finishSort(true));
	list.addEventListener('pointercancel', () => finishSort(sort ? sort.active : false));
	list.addEventListener('contextmenu', (event) => event.preventDefault());

	// Keeps the page and the list from scrolling while an item is being dragged.
	list.addEventListener('touchmove', function (event) {
		if (sort && sort.active) {
			event.preventDefault();
		}
	}, { passive: false });

	// ---------- Queue viewer ----------
	let viewing = false;
	let position = 0;
	let slide = null;
	const ghosts = new Set();
	let swipe = null;

	function startViewing(index) {
		if (queue.length === 0 || index < 0) {
			return;
		}

		exitSelection();
		closeDrawer();
		viewing = true;
		position = Math.min(index, queue.length - 1);
		body.classList.add('queue-viewing');
		applyTheme(perfumes.get(queue[position]).theme);
		panel.style.translate = '';
		catalog.open(queue[position], fab);
		nav.hidden = false;
		setNavExpanded(false);
		renderNav();
	}

	function stopViewing() {
		viewing = false;
		nav.hidden = true;
		swipe = null;
		cancelSlide();
		clearGhosts();
		panel.style.translate = '';
		panel.classList.remove('is-swiping');
		body.classList.remove('queue-viewing');
		applyTheme(pageTheme);
		setNavExpanded(false);
	}

	function showCurrent() {
		const id = queue[position];
		applyTheme(perfumes.get(id).theme);
		catalog.show(id);
		renderNav();
	}

	function cancelSlide() {
		if (slide) {
			slide.cancel();
			slide = null;
		}
	}

	function clearGhosts() {
		ghosts.forEach((ghost) => ghost.remove());
		ghosts.clear();
	}

	function currentOffset() {
		const value = parseFloat(getComputedStyle(panel).translate);
		return Number.isFinite(value) ? value : 0;
	}

	// Snapshot of the item on screen, so it keeps sliding out while the next one slides in beside it.
	function createGhost(offsetX) {
		const styles = getComputedStyle(body);
		const ghost = panel.cloneNode(true);
		ghost.classList.add('is-queue-ghost');
		ghost.classList.remove('is-swiping');
		ghost.removeAttribute('role');
		ghost.removeAttribute('aria-modal');
		ghost.removeAttribute('aria-labelledby');
		ghost.removeAttribute('tabindex');
		ghost.setAttribute('aria-hidden', 'true');
		ghost.inert = true;
		ghost.querySelectorAll('[id]').forEach((element) => element.removeAttribute('id'));
		ghost.querySelectorAll('[name]').forEach((element) => element.removeAttribute('name'));
		themeVariables.forEach((name) => ghost.style.setProperty(name, styles.getPropertyValue(name)));
		ghost.style.left = `${panel.offsetLeft}px`;
		ghost.style.top = `${panel.offsetTop}px`;
		ghost.style.width = `${panel.offsetWidth}px`;
		ghost.style.height = `${panel.offsetHeight}px`;
		ghost.style.translate = `${offsetX}px 0`;
		const scrollTop = panel.scrollTop;
		panel.after(ghost);
		ghost.scrollTop = scrollTop;
		ghosts.add(ghost);
		return ghost;
	}

	function go(index, direction, fromX) {
		if (!viewing) {
			return;
		}

		const dir = direction || (index > position ? 1 : -1);
		const startX = fromX === undefined ? currentOffset() : fromX;
		if (index < 0 || index >= queue.length) {
			cancelSlide();
			bounce(dir, startX);
			return;
		}

		if (index === position) {
			cancelSlide();
			springBack(startX);
			return;
		}

		cancelSlide();
		position = index;
		if (reducedMotion.matches || typeof panel.animate !== 'function') {
			panel.style.translate = '';
			showCurrent();
			return;
		}

		// Both items travel together, side by side, with the same timing: one leaves while the other arrives.
		const travel = panel.offsetWidth + slideGapPx;
		const timing = { duration: slideDurationMs, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' };
		const ghost = createGhost(startX);
		panel.style.translate = '';
		showCurrent();

		const leave = ghost.animate(
			[
				{ translate: `${startX}px 0`, opacity: 1 },
				{ translate: `${-dir * travel}px 0`, opacity: 0.6 }
			],
			{ ...timing, fill: 'forwards' });
		leave.finished.catch(() => { }).then(function () {
			ghost.remove();
			ghosts.delete(ghost);
		});

		const enter = panel.animate(
			[
				{ translate: `${startX + dir * travel}px 0` },
				{ translate: '0px 0' }
			],
			timing);
		slide = enter;
		enter.finished.then(function () {
			if (slide === enter) {
				slide = null;
			}
		}).catch(() => { });
	}

	function springBack(fromX) {
		panel.style.translate = '';
		if (!fromX || reducedMotion.matches || typeof panel.animate !== 'function') {
			return;
		}

		panel.animate(
			[{ translate: `${fromX}px 0` }, { translate: '0px 0' }],
			{ duration: 280, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' });
	}

	function bounce(direction, fromX) {
		panel.style.translate = '';
		if (reducedMotion.matches || typeof panel.animate !== 'function') {
			return;
		}

		panel.animate(
			[
				{ translate: `${fromX}px 0` },
				{ translate: `${-direction * 28}px 0` },
				{ translate: '0px 0' }
			],
			{ duration: 360, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' });
		vibrate(10);
	}

	panel.addEventListener('pointerdown', function (event) {
		if (!viewing || (event.pointerType === 'mouse' && event.button !== 0) || event.target.closest('input, select, textarea')) {
			return;
		}

		swipe = {
			pointerId: event.pointerId,
			startX: event.clientX,
			startY: event.clientY,
			lastX: event.clientX,
			lastTime: performance.now(),
			velocity: 0,
			dx: 0,
			shown: 0,
			baseX: 0,
			dragging: false
		};
	});

	panel.addEventListener('pointermove', function (event) {
		if (!swipe || event.pointerId !== swipe.pointerId) {
			return;
		}

		const dx = event.clientX - swipe.startX;
		const dy = event.clientY - swipe.startY;
		if (!swipe.dragging) {
			if (Math.abs(dx) > moveTolerancePx && Math.abs(dx) > Math.abs(dy) * 1.2) {
				swipe.baseX = currentOffset();
				cancelSlide();
				swipe.dragging = true;
				panel.classList.add('is-swiping');
				try {
					panel.setPointerCapture(event.pointerId);
				} catch {
					// Capture is best effort.
				}
			} else {
				if (Math.abs(dy) > moveTolerancePx) {
					swipe = null;
				}

				return;
			}
		}

		const atEdge = (dx > 0 && position === 0) || (dx < 0 && position === queue.length - 1);
		const shown = swipe.baseX + (atEdge ? dx * edgeResistance : dx);
		panel.style.translate = `${shown}px 0`;

		const now = performance.now();
		const elapsed = now - swipe.lastTime;
		if (elapsed > 0) {
			swipe.velocity = 0.8 * ((event.clientX - swipe.lastX) / elapsed) + 0.2 * swipe.velocity;
		}

		swipe.lastX = event.clientX;
		swipe.lastTime = now;
		swipe.dx = dx;
		swipe.shown = shown;
	});

	function endSwipe(cancelled) {
		if (!swipe) {
			return;
		}

		const finished = swipe;
		swipe = null;
		if (!finished.dragging) {
			return;
		}

		suppressClicks();
		panel.classList.remove('is-swiping');
		const direction = finished.dx < 0 ? 1 : -1;
		const farEnough = Math.abs(finished.dx) > panel.offsetWidth * swipeDistanceRatio;
		const fastEnough = Math.abs(finished.velocity) > swipeVelocity && Math.sign(finished.velocity) === Math.sign(finished.dx);
		if (!cancelled && (farEnough || fastEnough)) {
			go(position + direction, direction, finished.shown);
		} else {
			springBack(finished.shown);
		}
	}

	panel.addEventListener('pointerup', () => endSwipe(false));
	panel.addEventListener('pointercancel', () => endSwipe(true));

	document.addEventListener('perfume-modal:closed', function () {
		if (viewing) {
			stopViewing();
		}
	});

	// ---------- Queue navigator (top popup) ----------
	function setNavExpanded(expanded) {
		nav.classList.toggle('is-expanded', expanded);
		navToggle.setAttribute('aria-expanded', String(expanded));
		if (expanded) {
			const current = navList.querySelector('.is-current');
			if (current) {
				current.scrollIntoView({ block: 'nearest' });
			}
		}
	}

	function renderNav() {
		const item = perfumes.get(queue[position]);
		navThumb.src = item.image;
		navPos.textContent = `${position + 1} / ${queue.length}`;
		navProgress.style.width = `${((position + 1) / queue.length) * 100}%`;

		navList.replaceChildren(...queue.map(function (id, index) {
			const entry = perfumes.get(id);
			const li = document.createElement('li');
			const button = document.createElement('button');
			button.type = 'button';
			button.className = 'seller-queue-nav-item';
			button.dataset.queueJump = String(index);
			if (index === position) {
				button.classList.add('is-current');
				button.setAttribute('aria-current', 'true');
			}

			const number = document.createElement('span');
			number.className = 'seller-queue-nav-item-pos';
			number.textContent = String(index + 1);

			const image = document.createElement('img');
			image.src = entry.image;
			image.alt = '';
			image.draggable = false;

			const text = document.createElement('span');
			text.className = 'seller-queue-nav-item-text';
			const name = document.createElement('span');
			name.className = 'seller-queue-nav-item-name';
			name.textContent = entry.name;
			const meta = document.createElement('span');
			meta.className = 'seller-queue-nav-item-meta';
			meta.textContent = [entry.brand, genderLabel(entry)].filter(Boolean).join(' · ');
			text.append(name, meta);

			button.append(number, image, text);
			li.appendChild(button);
			return li;
		}));
	}

	navToggle.addEventListener('click', () => setNavExpanded(!nav.classList.contains('is-expanded')));
	navExit.addEventListener('click', function () {
		setNavExpanded(false);
		catalog.close();
	});

	navList.addEventListener('click', function (event) {
		const jump = event.target.closest('[data-queue-jump]');
		if (!jump) {
			return;
		}

		const index = Number(jump.dataset.queueJump);
		setNavExpanded(false);
		go(index, index > position ? 1 : -1);
	});

	// ---------- Keyboard ----------
	document.addEventListener('keydown', function (event) {
		if (viewing) {
			if (event.key === 'Escape' && nav.classList.contains('is-expanded')) {
				event.stopPropagation();
				setNavExpanded(false);
				navToggle.focus();
			} else if (event.key === 'ArrowRight') {
				go(position + 1, 1);
			} else if (event.key === 'ArrowLeft') {
				go(position - 1, -1);
			}

			return;
		}

		if (event.key === 'Escape') {
			if (selecting) {
				exitSelection();
			} else if (drawer.classList.contains('is-open')) {
				closeDrawer();
				fab.focus();
			}
		}
	}, true);

	window.addEventListener('storage', function (event) {
		if (event.key === storageKey && !viewing && !sort) {
			queue = load();
			renderQueue();
		}
	});

	renderQueue();
})();
