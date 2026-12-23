-- Tots els punts de cada ruta, amb les hores, en format compacte (Services/Compacte.cs). Executar-ho un cop, després de 01-rutes.sql.
-- Serveix per buscar camins sense haver de baixar els fitxers originals.

alter table public.rutes add column punts text check (char_length(punts) <= 5000000);
grant update (punts) on public.rutes to authenticated;
notify pgrst, 'reload schema';
