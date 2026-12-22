(() => {
    document.querySelectorAll('.portal-dropzone').forEach(zone => {
        const input = zone.querySelector('.portal-file-input');
        const name = zone.querySelector('strong');
        if (!input) return;

        const showName = () => {
            if (input.files?.length && name) name.textContent = input.files[0].name;
        };
        ['dragenter', 'dragover'].forEach(eventName => zone.addEventListener(eventName, event => {
            event.preventDefault();
            zone.classList.add('is-dragging');
        }));
        ['dragleave', 'drop'].forEach(eventName => zone.addEventListener(eventName, event => {
            event.preventDefault();
            zone.classList.remove('is-dragging');
        }));
        zone.addEventListener('drop', event => {
            if (!event.dataTransfer?.files?.length) return;
            const transfer = new DataTransfer();
            transfer.items.add(event.dataTransfer.files[0]);
            input.files = transfer.files;
            showName();
        });
        input.addEventListener('change', showName);
    });
})();
