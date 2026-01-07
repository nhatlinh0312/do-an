(() => {
    const resolveElement = (selectorOrElement) => {
        if (!selectorOrElement) {
            return null;
        }
        if (typeof selectorOrElement === 'string') {
            return document.querySelector(selectorOrElement);
        }
        return selectorOrElement;
    };

    const slugify = (value) => {
        return (value || '')
            .toString()
            .toLowerCase()
            .normalize('NFD')
            .replace(/[\u0300-\u036f]/g, '')
            .replace(/đ/g, 'd')
            .replace(/[^a-z0-9\s-]/g, '')
            .replace(/\s+/g, '-')
            .replace(/-+/g, '-')
            .replace(/^-+|-+$/g, '');
    };

    const initSlugAutoSync = (options) => {
        const {
            source,
            target,
            form,
            keepManualOnceSet = true
        } = options || {};

        const sourceEl = resolveElement(source);
        const targetEl = resolveElement(target);
        if (!sourceEl || !targetEl) {
            return;
        }

        let slugManuallyEdited = keepManualOnceSet && !!targetEl.value;

        const updateSlugFromSource = () => {
            if (keepManualOnceSet && slugManuallyEdited && targetEl.value) {
                return;
            }
            targetEl.value = slugify(sourceEl.value);
        };

        const sanitizeSlugInput = () => {
            const sanitized = slugify(targetEl.value);
            if (targetEl.value !== sanitized) {
                targetEl.value = sanitized;
            }
            slugManuallyEdited = keepManualOnceSet && sanitized.length > 0;
        };

        sourceEl.addEventListener('input', updateSlugFromSource);
        targetEl.addEventListener('input', sanitizeSlugInput);
        targetEl.addEventListener('focus', () => {
            if (!keepManualOnceSet) {
                return;
            }
            if (targetEl.value) {
                slugManuallyEdited = true;
            }
        });

        const attachSubmitSanitizer = (formEl) => {
            if (!formEl) {
                return;
            }
            formEl.addEventListener('submit', () => {
                const finalValue = slugify(targetEl.value || sourceEl.value);
                targetEl.value = finalValue;
            }, { capture: true });
        };

        if (form) {
            attachSubmitSanitizer(resolveElement(form));
        } else if (targetEl.form) {
            attachSubmitSanitizer(targetEl.form);
        }

        // Khởi tạo lần đầu
        updateSlugFromSource();
    };

    window.AdminSlug = window.AdminSlug || {};
    window.AdminSlug.slugify = slugify;
    window.AdminSlug.initSlugAutoSync = initSlugAutoSync;
})();

