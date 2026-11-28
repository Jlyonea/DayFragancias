// Product detail modal with balloon animation for the catalog pages.
(function () {
	const modal = document.getElementById('perfume-modal');
	if (!modal) {
		return;
	}

	const panel = modal.querySelector('.perfume-modal-panel');
	const content = modal.querySelector('.perfume-modal-content');
	const closeFallbackDelayMs = 400;
	let lastTrigger = null;
	let isClosing = false;

	function openModal(card) {
		const template = document.getElementById(`perfume-detail-${card.dataset.perfumeId}`);
		if (!template) {
			return;
		}

		lastTrigger = card;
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

		if (lastTrigger) {
			lastTrigger.focus();
		}
	}

	function closeModal() {
		if (modal.hidden || isClosing) {
			return;
		}

		isClosing = true;
		modal.classList.add('is-closing');
		setTimeout(finishClose, closeFallbackDelayMs);
	}

	document.querySelectorAll('.perfume-card').forEach(function (card) {
		card.addEventListener('click', function () {
			openModal(card);
		});
	});

	modal.querySelectorAll('[data-modal-close]').forEach(function (element) {
		element.addEventListener('click', closeModal);
	});

	panel.addEventListener('animationend', function (event) {
		if (event.target === panel && modal.classList.contains('is-closing')) {
			finishClose();
		}
	});

	document.addEventListener('keydown', function (event) {
		if (event.key === 'Escape') {
			closeModal();
		}
	});
})();
