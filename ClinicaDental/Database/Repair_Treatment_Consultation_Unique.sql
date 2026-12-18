-- Supabase's DDL defines one treatment plan per consultation in the EF model,
-- but the treatment table is missing the matching unique index.
-- This check fails safely if duplicate plans already exist; resolve those rows first.
DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM public.tratamiento
        GROUP BY id_consulta
        HAVING COUNT(*) > 1
    ) THEN
        RAISE EXCEPTION 'Hay consultas con más de un tratamiento. Corrija esos duplicados antes de crear el índice.';
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_tratamiento_id_consulta
    ON public.tratamiento (id_consulta);
