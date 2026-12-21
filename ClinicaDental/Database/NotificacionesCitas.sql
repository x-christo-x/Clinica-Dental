-- Ejecutar una vez en el SQL Editor de Supabase antes de desplegar esta versión.
BEGIN;
ALTER TABLE public.paciente
    ADD COLUMN IF NOT EXISTS notificaciones_whatsapp boolean NOT NULL DEFAULT false;
ALTER TABLE public.recordatorio_cita
    ADD COLUMN IF NOT EXISTS tipo_evento varchar(20);
CREATE UNIQUE INDEX IF NOT EXISTS ux_recordatorio_cita_evento
    ON public.recordatorio_cita (id_cita, canal, tipo_evento)
    WHERE tipo_evento IS NOT NULL;
COMMIT;
