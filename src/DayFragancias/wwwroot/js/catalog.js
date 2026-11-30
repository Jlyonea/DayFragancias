// Product detail modal with balloon animation for the catalog pages.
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

	function openModal(trigger) {
		const template = document.getElementById(`perfume-detail-${trigger.dataset.perfumeId}`);
		if (!template) {
			return;
		}

		const card = trigger.closest('.perfume-card') || trigger;
		lastTrigger = trigger;
		isClosing = false;
		content.replaceChildren(template.content.cloneNode(true));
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

	document.querySelectorAll('.perfume-card-open').forEach(function (trigger) {
		trigger.addEventListener('click', function () {
			openModal(trigger);
		});
	});

	content.addEventListener('click', function (event) {
		const thumb = event.target.closest('[data-gallery-thumb]');
		if (thumb) {
			showGalleryImage(thumb);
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

	openFromHash();
})();
