// Shopping cart stored in localStorage with WhatsApp checkout.
(function () {
	const storageKey = 'dayfragrancias-cart';
	const legacyStorageKey = 'dayfragancias-cart';
	const panel = document.getElementById('cart-panel');
	if (!panel) {
		return;
	}

	const itemsList = panel.querySelector('[data-cart-items]');
	const emptyMessage = panel.querySelector('[data-cart-empty]');
	const totalLabel = panel.querySelector('[data-cart-total]');
	const sendButton = panel.querySelector('[data-cart-send]');
	const clearButton = panel.querySelector('[data-cart-clear]');
	const countBadges = document.querySelectorAll('[data-cart-count]');
	const whatsAppPhone = (panel.dataset.whatsappPhone || '').replace(/\D/g, '');
	const currency = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
	const addedFeedbackMs = 900;
	const modalCloseFallbackMs = 500;
	const mobileQuery = window.matchMedia('(max-width: 767.98px)');

	let items = loadItems();

	function loadItems() {
		try {
			migrateLegacyKey();
			const stored = JSON.parse(localStorage.getItem(storageKey) || '[]');
			return Array.isArray(stored)
				? stored
					.filter((item) => item && item.id && item.quantity > 0 && Number.isFinite(item.price))
					.map((item) => ({ ...item, key: item.key || buildKey(item.id, item.size) }))
				: [];
		} catch {
			return [];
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

	function buildKey(id, size) {
		return `${id}|${size || ''}`;
	}

	function getMaxQuantity(item) {
		return Number.isFinite(item.stock) && item.stock > 0 ? item.stock : Infinity;
	}

	function saveItems() {
		try {
			localStorage.setItem(storageKey, JSON.stringify(items));
		} catch {
			// Storage unavailable (private mode or quota); cart keeps working for this page.
		}
	}

	function formatPrice(value) {
		return currency.format(value).replace(/\u00a0/g, ' ');
	}

	function getTotal() {
		return items.reduce((sum, item) => sum + item.price * item.quantity, 0);
	}

	function getCount() {
		return items.reduce((sum, item) => sum + item.quantity, 0);
	}

	function createButton(className, action, label, text) {
		const button = document.createElement('button');
		button.type = 'button';
		button.className = className;
		button.dataset.cartAction = action;
		button.setAttribute('aria-label', label);
		button.textContent = text;
		return button;
	}

	function createItemElement(item) {
		const li = document.createElement('li');
		li.className = 'cart-item';
		li.dataset.cartItemId = item.key;

		const image = document.createElement('img');
		image.className = 'cart-item-image';
		image.src = item.image;
		image.alt = item.name;
		image.loading = 'lazy';

		const info = document.createElement('div');
		const name = document.createElement('div');
		name.className = 'cart-item-name';
		name.textContent = item.name;

		const price = document.createElement('div');
		price.className = 'cart-item-price';
		price.textContent = [item.size, formatPrice(item.price)].filter(Boolean).join(' \u00b7 ');

		const controls = document.createElement('div');
		controls.className = 'cart-item-controls';

		const quantity = document.createElement('span');
		quantity.className = 'cart-item-quantity';
		quantity.textContent = item.quantity;

		const increaseButton = createButton('cart-qty-button', 'increase', `Aumentar quantidade de ${item.name}`, '+');
		increaseButton.disabled = item.quantity >= getMaxQuantity(item);
		if (increaseButton.disabled) {
			increaseButton.title = 'Limite do estoque';
		}

		controls.append(
			createButton('cart-qty-button', 'decrease', `Diminuir quantidade de ${item.name}`, '\u2212'),
			quantity,
			increaseButton,
			createButton('cart-item-remove', 'remove', `Remover ${item.name} do carrinho`, 'Remover'));

		info.append(name, price, controls);

		const subtotal = document.createElement('div');
		subtotal.className = 'cart-item-subtotal';
		subtotal.textContent = formatPrice(item.price * item.quantity);

		li.append(image, info, subtotal);
		return li;
	}

	function render() {
		itemsList.replaceChildren(...items.map(createItemElement));

		const isEmpty = items.length === 0;
		emptyMessage.hidden = !isEmpty;
		itemsList.hidden = isEmpty;
		totalLabel.textContent = formatPrice(getTotal());
		sendButton.disabled = isEmpty || !whatsAppPhone;
		clearButton.hidden = isEmpty;

		const count = getCount();
		countBadges.forEach((badge) => {
			badge.textContent = count;
			badge.hidden = count === 0;
		});
	}

	function bumpBadges() {
		countBadges.forEach((badge) => {
			badge.classList.remove('is-bumped');
			void badge.offsetWidth;
			badge.classList.add('is-bumped');
		});
	}

	function openPanel() {
		if (window.bootstrap) {
			window.bootstrap.Offcanvas.getOrCreateInstance(panel).show();
		}
	}

	function addItem(button) {
		const id = button.dataset.cartId;
		const price = Number.parseFloat(button.dataset.cartPrice);
		if (!id || !Number.isFinite(price) || button.disabled) {
			return;
		}

		const size = button.dataset.cartSize || '';
		const stock = Number.parseInt(button.dataset.cartStock, 10);
		const key = buildKey(id, size);
		const existing = items.find((item) => item.key === key);
		if (existing) {
			existing.stock = Number.isFinite(stock) ? stock : existing.stock;
			if (existing.quantity >= getMaxQuantity(existing)) {
				openPanelForButton(button);
				return;
			}

			existing.quantity += 1;
		} else {
			items.push({
				key,
				id,
				name: button.dataset.cartName || '',
				brand: button.dataset.cartBrand || '',
				size,
				price,
				stock: Number.isFinite(stock) ? stock : null,
				image: button.dataset.cartImage || '',
				quantity: 1
			});
		}

		saveItems();
		render();
		bumpBadges();

		button.classList.add('is-added');
		window.setTimeout(() => button.classList.remove('is-added'), addedFeedbackMs);

		document.dispatchEvent(new CustomEvent('cart:item-added', { detail: { id } }));

		openPanelForButton(button);
	}

	function openPanelForButton(button) {
		if (mobileQuery.matches) {
			return;
		}

		const modal = button.closest('.perfume-modal');
		if (modal && !modal.hidden) {
			openPanelAfterModalClose();
		} else {
			openPanel();
		}
	}

	function openPanelAfterModalClose() {
		let opened = false;
		const open = () => {
			if (!opened) {
				opened = true;
				openPanel();
			}
		};

		document.addEventListener('perfume-modal:closed', open, { once: true });
		window.setTimeout(open, modalCloseFallbackMs);
	}

	function changeQuantity(key, delta) {
		const item = items.find((entry) => entry.key === key);
		if (!item) {
			return;
		}

		item.quantity = Math.min(item.quantity + delta, getMaxQuantity(item));
		if (item.quantity <= 0) {
			items = items.filter((entry) => entry.key !== key);
		}

		saveItems();
		render();
	}

	function removeItem(key) {
		items = items.filter((entry) => entry.key !== key);
		saveItems();
		render();
	}

	function clearItems() {
		if (items.length === 0) {
			return;
		}

		items = [];
		saveItems();
		render();
	}

	function buildWhatsAppMessage() {
		const lines = items.map((item, index) => {
			const title = [item.name, item.brand && `(${item.brand})`].filter(Boolean).join(' ');
			const details = [item.size, `${item.quantity}x ${formatPrice(item.price)}`].filter(Boolean).join(' | ');
			return `${index + 1}. *${title}*\n   ${details} = ${formatPrice(item.price * item.quantity)}`;
		});

		const count = getCount();
		return [
			'Ol\u00e1! Vim pelo site da *DayFragr\u00e2ncias* e tenho interesse nestes produtos:',
			'',
			...lines,
			'',
			`*Total (${count} ${count === 1 ? 'item' : 'itens'}): ${formatPrice(getTotal())}*`,
			'',
			'Poderia confirmar a disponibilidade e as formas de pagamento e entrega?'
		].join('\n');
	}

	function sendToWhatsApp() {
		if (items.length === 0 || !whatsAppPhone) {
			return;
		}

		const url = `https://wa.me/${whatsAppPhone}?text=${encodeURIComponent(buildWhatsAppMessage())}`;
		window.open(url, '_blank', 'noopener');
	}

	document.addEventListener('click', (event) => {
		const addButton = event.target.closest('[data-cart-add]');
		if (addButton) {
			event.preventDefault();
			event.stopPropagation();
			addItem(addButton);
		}
	});

	itemsList.addEventListener('click', (event) => {
		const actionButton = event.target.closest('[data-cart-action]');
		if (!actionButton) {
			return;
		}

		const id = actionButton.closest('[data-cart-item-id]')?.dataset.cartItemId;
		switch (actionButton.dataset.cartAction) {
			case 'increase':
				changeQuantity(id, 1);
				break;
			case 'decrease':
				changeQuantity(id, -1);
				break;
			case 'remove':
				removeItem(id);
				break;
		}
	});

	sendButton.addEventListener('click', sendToWhatsApp);
	clearButton.addEventListener('click', clearItems);

	panel.addEventListener('show.bs.offcanvas', () => document.body.classList.add('cart-open'));
	panel.addEventListener('hidden.bs.offcanvas', () => document.body.classList.remove('cart-open'));

	window.addEventListener('storage', (event) => {
		if (event.key === storageKey) {
			items = loadItems();
			render();
		}
	});

	render();
})();
