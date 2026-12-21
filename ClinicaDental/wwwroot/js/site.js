(() => {
    document.querySelectorAll('[data-toggle-password]').forEach(toggle => {
        const wrapper = toggle.closest('.password-field');
        const field = wrapper?.querySelector('input');
        if (!field) return;
        toggle.addEventListener('click', () => {
            const visible = field.type === 'password';
            field.type = visible ? 'text' : 'password';
            toggle.setAttribute('aria-pressed', String(visible));
            toggle.setAttribute('aria-label', visible ? 'Ocultar contraseña' : 'Mostrar contraseña');
            toggle.classList.toggle('is-visible', visible);
        });
    });

    const registerForm = document.querySelector('[data-register-form]');
    registerForm?.addEventListener('submit', () => {
        const submitButton = registerForm.querySelector('[data-register-submit]');
        const progress = registerForm.querySelector('[data-register-progress]');
        if (submitButton) {
            submitButton.disabled = true;
            submitButton.classList.add('is-loading');
            const label = submitButton.querySelector('.submit-label');
            if (label) label.textContent = 'Enviando…';
        }
        if (progress) progress.hidden = false;
    });

    const birthDate = document.querySelector('[data-birth-date]');
    const guardianFields = document.querySelector('#guardian-fields');
    const accountEmailLabel = document.querySelector('[data-account-email-label]');
    const refreshGuardianFields = () => {
        if (!birthDate || !guardianFields || !birthDate.value) return;
        const [year, month, day] = birthDate.value.split('-').map(Number);
        const today = new Date();
        let age = today.getFullYear() - year;
        if (today.getMonth() + 1 < month || (today.getMonth() + 1 === month && today.getDate() < day)) age--;
        const minor = age >= 0 && age < 18;
        guardianFields.hidden = !minor;
        guardianFields.querySelectorAll('[data-guardian-required]').forEach(field => {
            if (minor) field.setAttribute('required', 'required');
            else field.removeAttribute('required');
        });
        if (accountEmailLabel) accountEmailLabel.textContent = minor ? 'Correo del padre, madre o tutor' : 'Correo electrónico';
    };
    birthDate?.addEventListener('change', refreshGuardianFields);
    birthDate?.addEventListener('input', refreshGuardianFields);
    refreshGuardianFields();

    document.querySelectorAll('[data-odontogram]').forEach(chart => {
        const panels = [...chart.querySelectorAll('.dental-chart[data-dentition]')];
        const tabs = [...chart.querySelectorAll('[data-select-dentition]')];
        const pieceInput = chart.querySelector('[data-selected-piece]');
        const typeInput = chart.querySelector('[data-selected-dentition]');
        const selectedText = chart.querySelector('[data-selected-tooth]');
        const saveButton = chart.querySelector('[data-save-tooth]');
        const activateDentition = dentition => {
            panels.forEach(panel => { panel.hidden = panel.dataset.dentition !== dentition; });
            tabs.forEach(tab => tab.setAttribute('aria-pressed', String(tab.dataset.selectDentition === dentition)));
            chart.querySelectorAll('.dental-tooth').forEach(tooth => tooth.classList.remove('selected'));
            if (pieceInput) pieceInput.value = '';
            if (typeInput) typeInput.value = dentition;
            if (selectedText) selectedText.textContent = 'ninguna';
            if (saveButton) saveButton.disabled = true;
        };
        const initial = chart.dataset.initialDentition || 'PERMANENTE';
        activateDentition(initial);
        tabs.forEach(tab => tab.addEventListener('click', () => activateDentition(tab.dataset.selectDentition)));
        chart.querySelectorAll('.dental-tooth').forEach(tooth => tooth.addEventListener('click', () => {
            chart.querySelectorAll('.dental-tooth').forEach(item => item.classList.remove('selected'));
            tooth.classList.add('selected');
            if (pieceInput) pieceInput.value = tooth.dataset.tooth;
            if (typeInput) typeInput.value = tooth.dataset.dentition;
            if (selectedText) selectedText.textContent = `${tooth.dataset.tooth} · ${tooth.dataset.state}`;
            if (saveButton) saveButton.disabled = false;
        }));
        chart.querySelector('#tooth-state')?.addEventListener('change', event => {
            const priority = chart.querySelector('#tooth-priority');
            if (!priority) return;
            priority.value = ['SANO', 'RESTAURADO', 'SELLANTE', 'AUSENTE'].includes(event.target.value) ? 'RUTINA' : 'PROGRAMAR';
        });
    });

    document.querySelectorAll('[data-portal-image]').forEach(input => {
        let previewUrl;
        input.addEventListener('change', () => {
            const preview = input.parentElement.querySelector('.portal-upload-preview');
            if (!preview) return;
            if (previewUrl) URL.revokeObjectURL(previewUrl);
            const file = input.files?.[0];
            preview.hidden = !file;
            if (file) {
                previewUrl = URL.createObjectURL(file);
                preview.src = previewUrl;
            } else {
                preview.removeAttribute('src');
            }
        });
    });

    const sections = document.querySelectorAll('[data-reveal]');
    if (!sections.length || !('IntersectionObserver' in window) || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    document.body.classList.add('reveal-ready');
    const observer = new IntersectionObserver(entries => {
        entries.forEach(entry => {
            if (!entry.isIntersecting) return;
            entry.target.classList.add('revealed');
            observer.unobserve(entry.target);
        });
    }, { threshold: 0.12 });
    sections.forEach(section => observer.observe(section));
})();
