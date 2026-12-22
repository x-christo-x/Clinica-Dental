(() => {
    const form = document.querySelector('[data-portal-appointment]');
    if (!form) return;

    const start = form.querySelector('[name="PreferredStart"]');
    const slot = form.querySelector('[data-portal-time-slot]');
    const help = form.querySelector('[data-portal-time-help]');
    const dentist = form.querySelector('[name="DentistId"]');
    const service = form.querySelector('[name="ServiceId"]');
    const patient = form.querySelector('[name="PatientId"]');
    if (!start || !slot || !dentist || !service || !patient) return;

    let request;
    let selectedTime = '';

    const datePart = () => start.value ? start.value.slice(0, 10) : '';

    const syncStart = () => {
        if (slot.value && datePart()) {
            start.value = `${datePart()}T${slot.value}`;
            start.dispatchEvent(new Event('input', { bubbles: true }));
        }
    };

    const resetSlot = (text, disabled = true) => {
        slot.replaceChildren(new Option(text, ''));
        slot.disabled = disabled;
    };

    const refresh = async () => {
        request?.abort();
        request = new AbortController();
        const date = datePart();
        selectedTime = start.value ? start.value.slice(11, 16) : selectedTime;
        resetSlot('Cargando horarios…');

        if (!date || !dentist.value || !service.value || !patient.value || patient.value === '0' || dentist.value === '0' || service.value === '0') {
            resetSlot('Selecciona paciente, profesional, servicio y fecha');
            help.textContent = 'Los horarios se comprobarán automáticamente.';
            return;
        }

        const url = new URL(form.dataset.url, window.location.origin);
        url.search = new URLSearchParams({
            fecha: date,
            odontologoId: dentist.value,
            servicioId: service.value,
            citaId: '0',
            pacienteId: patient.value
        });

        try {
            const response = await fetch(url, { headers: { Accept: 'application/json' }, signal: request.signal });
            if (!response.ok) throw new Error('No se pudo consultar la disponibilidad.');
            const slots = await response.json();
            resetSlot(slots.length ? 'Selecciona un horario' : 'Sin horarios disponibles', !slots.length);
            slots.forEach(value => slot.add(new Option(value, value)));
            if (selectedTime && slots.includes(selectedTime)) slot.value = selectedTime;
            help.textContent = slots.length
                ? 'Solo se muestran horas dentro de la jornada del profesional y libres de citas confirmadas.'
                : 'Prueba otra fecha o profesional.';
            slot.disabled = !slots.length;
        } catch (error) {
            if (error.name === 'AbortError') return;
            resetSlot('No se pudieron cargar los horarios');
            help.textContent = 'Revisa tu conexión o cambia la fecha para volver a intentar.';
        }
    };

    [dentist, service, patient].forEach(control => control.addEventListener('change', refresh));
    start.addEventListener('change', refresh);
    slot.addEventListener('change', syncStart);
    form.addEventListener('submit', syncStart);
    refresh();
})();
