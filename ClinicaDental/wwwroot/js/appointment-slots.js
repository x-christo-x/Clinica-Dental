(() => {
    const box = document.querySelector('[data-appointment-slots]');
    if (!box) return;
    const form = box.closest('form');
    const day = box.querySelector('input[type=date]');
    const start = box.querySelector('[name=fecha_hora_inicio]');
    const end = box.querySelector('[name=fecha_hora_fin]');
    const time = form.querySelector('#appointment-time');
    const help = form.querySelector('#appointment-time-help');
    const dentist = form.querySelector('[name=id_odontologo]');
    const service = form.querySelector('[name=id_servicio]');
    const patient = form.querySelector('[name=id_paciente]');
    const submit = form.querySelector('button[type=submit]');
    let selected = box.dataset.selected;
    let request;
    const sync = () => {
        start.value = time.value ? `${day.value}T${time.value}` : '';
        // The server calculates the actual end from the selected service.
        end.value = start.value;
        if (submit) submit.disabled = !time.value;
    };
    const refresh = async () => {
        request?.abort();
        request = new AbortController();
        time.replaceChildren(new Option('Cargando horarios…', ''));
        time.disabled = true;
        sync();
        if (!day.value || !dentist?.value || !service?.value) {
            time.replaceChildren(new Option('Selecciona fecha, profesional y servicio', ''));
            return;
        }
        const url = new URL(box.dataset.url, location.origin);
        url.search = new URLSearchParams({ fecha: day.value, odontologoId: dentist.value, servicioId: service.value,
            citaId: box.dataset.id || '0', pacienteId: patient?.value || '0' });
        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok) throw new Error('load');
            const slots = await response.json();
            time.replaceChildren(new Option(slots.length ? 'Selecciona un horario' : 'Sin horarios disponibles', ''));
            slots.forEach(slot => time.add(new Option(slot, slot)));
            if (slots.includes(selected)) time.value = selected;
            selected = '';
            time.disabled = !slots.length;
            help.textContent = slots.length ? 'Se muestran las horas libres del profesional.' : 'Prueba otra fecha o profesional.';
            sync();
        } catch (error) {
            if (error.name === 'AbortError') return;
            time.replaceChildren(new Option('No se pudieron cargar los horarios', ''));
            help.textContent = 'Cambia la fecha para volver a intentar.';
        }
    };
    [day, dentist, service, patient].forEach(input => input?.addEventListener('change', refresh));
    time.addEventListener('change', sync);
    form.addEventListener('submit', sync);
    refresh();
})();
