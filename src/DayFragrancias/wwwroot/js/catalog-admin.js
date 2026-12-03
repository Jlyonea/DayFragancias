// Catalog admin (/admin/catalogo): busy state on the spreadsheet forms and photo upload, one photo per request,
// reduced in the browser first so phone/camera pictures do not hit the 5 MB limit.
(() => {
	'use strict';

	const MAX_SIDE = 1400;
	const QUALITY = 0.85;
	const SHRINK_ABOVE_BYTES = 1024 * 1024;

	document.querySelectorAll('[data-catalog-upload]').forEach((form) => {
		form.addEventListener('submit', () => {
			const button = form.querySelector('button[type="submit"]');
			if (button) {
				button.disabled = true;
				button.textContent = form.dataset.catalogUpload || 'Enviando...';
			}
		});
	});

	// Product links typed on the photos page are only stored when "Salvar associações" is clicked; warn before leaving without saving.
	const linksForm = document.getElementById('photo-links-form');
	if (linksForm) {
		let unsaved = false;
		document.querySelectorAll('[form="photo-links-form"]').forEach((field) => {
			field.addEventListener('change', () => { unsaved = true; });
		});
		linksForm.addEventListener('submit', () => { unsaved = false; });
		window.addEventListener('beforeunload', (event) => {
			if (unsaved) {
				event.preventDefault();
				event.returnValue = '';
			}
		});
	}

	const photoForm = document.querySelector('[data-photo-upload]');
	if (!photoForm) {
		return;
	}

	const input = photoForm.querySelector('input[type="file"]');
	const button = photoForm.querySelector('button[type="submit"]');
	const progress = document.querySelector('[data-photo-progress]');
	const token = photoForm.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

	photoForm.addEventListener('submit', async (event) => {
		event.preventDefault();
		const files = Array.from(input.files || []);
		if (files.length === 0) {
			return;
		}

		button.disabled = true;
		input.disabled = true;
		progress.replaceChildren();
		let failures = 0;

		for (const file of files) {
			const item = addLine(`${file.name}: preparando...`);
			try {
				const content = await shrink(file);
				item.textContent = `${file.name}: enviando...`;
				const result = await send(content, file.name);
				item.textContent = `${file.name}: ${result}`;
				item.classList.add('is-ok');
			} catch (error) {
				failures++;
				item.textContent = `${file.name}: ${error.message}`;
				item.classList.add('is-error');
			}
		}

		button.disabled = false;
		input.disabled = false;
		input.value = '';
		if (failures === 0) {
			addLine('Concluído. Atualizando a página...');
			setTimeout(() => window.location.reload(), 1200);
		} else {
			addLine(`${failures} foto(s) não enviada(s). Recarregue a página para ver as que foram enviadas.`);
		}
	});

	function addLine(text) {
		const item = document.createElement('li');
		item.textContent = text;
		progress.append(item);
		return item;
	}

	async function send(content, fileName) {
		const body = new FormData();
		body.append('photo', content, fileName);
		body.append('__RequestVerificationToken', token);

		let response;
		try {
			response = await fetch(photoForm.action, { method: 'POST', body, credentials: 'same-origin' });
		} catch {
			throw new Error('sem conexão com o site. Tente de novo.');
		}

		const isJson = (response.headers.get('content-type') || '').includes('application/json');
		if (!isJson) {
			if (response.status === 413) {
				throw new Error('arquivo grande demais (máximo 5 MB).');
			}

			throw new Error(response.redirected || response.ok
				? 'sua sessão expirou. Recarregue a página e entre com o PIN.'
				: `a página expirou (erro ${response.status}). Recarregue e tente de novo.`);
		}

		const result = await response.json();
		if (!response.ok || !result.ok) {
			throw new Error(result.message || `erro ${response.status}.`);
		}

		return result.message;
	}

	// Keeps the type and the name, so the file name typed in the spreadsheet still matches.
	async function shrink(file) {
		if (typeof createImageBitmap !== 'function' || !/^image\/(jpeg|png|webp)$/.test(file.type)) {
			return file;
		}

		let bitmap;
		try {
			bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
		} catch {
			return file;
		}

		const scale = Math.min(1, MAX_SIDE / Math.max(bitmap.width, bitmap.height));
		if (scale === 1 && file.size <= SHRINK_ABOVE_BYTES) {
			bitmap.close();
			return file;
		}

		const canvas = document.createElement('canvas');
		canvas.width = Math.max(1, Math.round(bitmap.width * scale));
		canvas.height = Math.max(1, Math.round(bitmap.height * scale));
		canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height);
		bitmap.close();

		const blob = await new Promise((resolve) => canvas.toBlob(resolve, file.type, QUALITY));

		// Some browsers cannot encode WEBP and silently return PNG; the original is sent in that case.
		return blob && blob.type === file.type && blob.size < file.size ? blob : file;
	}
})();
