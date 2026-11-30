// Shopping cart stored in localStorage with WhatsApp checkout.
(function () {
	const storageKey = 'dayfragancias-cart';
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

	let items = loadItems();

	function loadItems() {
		try {
			const stored = JSON.parse(localStorage.getItem(storageKey) || '[]');
			return Array.isArray(stored)
				? stored.filter((item) => item && item.id && item.quantity > 0 && Number.isFinite(item.price))
				: [];
		} catch {
			return [];
		}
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
		li.dataset.cartItemId = item.id;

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
		price.textContent = formatPrice(item.price);

		const controls = document.createElement('div');
		controls.className = 'cart-item-controls';

		const quantity = document.createElement('span');
		quantity.className = 'cart-item-quantity';
		quantity.textContent = item.quantity;

		controls.append(
			createButton('cart-qty-button', 'decrease', `Diminuir quantidade de ${item.name}`, '\u2212'),
			quantity,
			createButton('cart-qty-button', 'increase', `Aumentar quantidade de ${item.name}`, '+'),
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
		if (!id || !Number.isFinite(price)) {
			return;
		}

		const existing = items.find((item) => item.id === id);
		if (existing) {
			existing.quantity += 1;
		} else {
			items.push({
				id,
				name: button.dataset.cartName || '',
				price,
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

	function changeQuantity(id, delta) {
		const item = items.find((entry) => entry.id === id);
		if (!item) {
			return;
		}

		item.quantity += delta;
		if (item.quantity <= 0) {
			items = items.filter((entry) => entry.id !== id);
		}

		saveItems();
		render();
	}

	function removeItem(id) {
		items = items.filter((entry) => entry.id !== id);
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
		const lines = items.map((item) =>
			`${item.quantity}x ${item.name} - ${formatPrice(item.price * item.quantity)}`);

		return `Olá, tenho interesse nestes produtos:\n${lines.join('\n')}\n\nTotal: ${formatPrice(getTotal())}`;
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

	window.addEventListener('storage', (event) => {
		if (event.key === storageKey) {
			items = loadItems();
			render();
		}
	});

	render();
})();
