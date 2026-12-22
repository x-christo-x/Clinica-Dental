(() => {
    const form = document.querySelector('[data-portal-appointment]');
    if (!form) return;

    const start = form.querySelector('[name="PreferredStart"]');
    const slot = form.querySelector('[data-portal-time-slot]');
    const help = form.querySelector('[data-portal-time-help]');
    const dentist = form.querySelector('[name="DentistId"]');
    const service = form.querySelector('[name="ServiceId"]');
    const patient = form.querySelector('[name="PatientId"]');
    if (!start || !dentist || !service || !patient) return;

    let slotRequest;
    let optionsRequest;
    let selectedTime = start.value ? start.value.slice(11, 16) : '';

    const datePart = () => start.value ? start.value.slice(0, 10) : '';
    const isPlaceholder = value => !value || value === '0';

    const syncStart = () => {
        if (!slot) return;
        if (slot.value && datePart()) {
            start.value = `${datePart()}T${slot.value}`;
            start.dispatchEvent(new Event('input', { bubbles: true }));
        }
    };

    const resetSlot = (text, disabled = true) => {
        if (!slot) return;
        slot.replaceChildren(new Option(text, ''));
        slot.disabled = disabled;
    };

    const replaceOptions = (select, items, placeholder, selectedValue) => {
        select.replaceChildren(new Option(placeholder, '0'));
        items.forEach(item => select.add(new Option(item.text, String(item.id))));
        const value = String(selectedValue || '');
        if ([...select.options].some(option => option.value === value)) select.value = value;
    };

    const refreshOptions = async (keepDentist = true) => {
        optionsRequest?.abort();
        const patientId = patient.value;
        if (isPlaceholder(patientId)) {
            replaceOptions(dentist, [], 'Selecciona un paciente');
            replaceOptions(service, [], 'Selecciona un profesional');
            return;
        }

        const previousDentist = keepDentist ? dentist.value : '0';
        const previousService = service.value;
        optionsRequest = new AbortController();
        const url = new URL(form.dataset.optionsUrl, window.location.origin);
        url.search = new URLSearchParams({ patientId, dentistId: previousDentist });
        try {
            const response = await fetch(url, { headers: { Accept: 'application/json' }, signal: optionsRequest.signal });
            if (!response.ok) throw new Error('options');
            const options = await response.json();
            replaceOptions(dentist, options.dentists ?? [], 'Selecciona un profesional', previousDentist);
            replaceOptions(service, options.services ?? [], 'Selecciona un servicio', previousService);
            if (!options.dentists?.length && help) help.textContent = 'No hay un profesional compatible con la edad del paciente.';
            else if (dentist.value && dentist.value !== previousDentist) service.value = '0';
        } catch (error) {
            if (error.name === 'AbortError') return;
            replaceOptions(dentist, [], 'No se pudieron filtrar profesionales');
            replaceOptions(service, [], 'Selecciona un profesional');
            if (help) help.textContent = 'No se pudieron filtrar las opciones. Actualiza la página e inténtalo nuevamente.';
        }
    };

    const refreshSlots = async () => {
        if (!slot) return;
        slotRequest?.abort();
        slotRequest = new AbortController();
        const date = datePart();
        selectedTime = start.value ? start.value.slice(11, 16) : selectedTime;
        resetSlot('Cargando horarios…');

        if (!date || isPlaceholder(dentist.value) || isPlaceholder(service.value) || isPlaceholder(patient.value)) {
            resetSlot('Selecciona paciente, profesional, servicio y fecha');
            return;
        }

        const url = new URL(form.dataset.url, window.location.origin);
        url.search = new URLSearchParams({ fecha: date, odontologoId: dentist.value, servicioId: service.value, citaId: '0', pacienteId: patient.value });
        try {
            const response = await fetch(url, { headers: { Accept: 'application/json' }, signal: slotRequest.signal });
            if (!response.ok) throw new Error('slots');
            const slots = await response.json();
            resetSlot(slots.length ? 'Selecciona un horario' : 'Sin horarios disponibles', !slots.length);
            slots.forEach(value => slot.add(new Option(value, value)));
            if (selectedTime && slots.includes(selectedTime)) slot.value = selectedTime;
            if (help) help.textContent = slots.length
                ? 'Solo se muestran horarios de la jornada del profesional y sin conflictos de agenda.'
                : 'Ese profesional no tiene horarios libres para esa fecha o no puede atender a este paciente.';
            slot.disabled = !slots.length;
        } catch (error) {
            if (error.name === 'AbortError') return;
            resetSlot('No se pudieron cargar los horarios');
            if (help) help.textContent = 'No se pudo consultar la disponibilidad. Actualiza la página e inténtalo nuevamente.';
        }
    };

    patient.addEventListener('change', async () => {
        await refreshOptions(false);
        await refreshSlots();
    });
    dentist.addEventListener('change', async () => {
        await refreshOptions(true);
        await refreshSlots();
    });
    service.addEventListener('change', refreshSlots);
    start.addEventListener('change', refreshSlots);
    slot?.addEventListener('change', syncStart);
    form.addEventListener('submit', syncStart);

    (async () => {
        await refreshOptions(true);
        await refreshSlots();
    })();
})();
