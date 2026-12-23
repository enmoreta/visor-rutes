-- Les rutes desades. Executar-ho un cop a Supabase → SQL Editor.
-- Cadascú només pot veure i tocar les seves files. Com que els registres nous estan desactivats, només hi ha un usuari.

create table public.rutes (
  id uuid primary key default gen_random_uuid(),
  usuari_id uuid not null default auth.uid() references auth.users (id) on delete cascade,
  nom text not null check (char_length(btrim(nom)) between 1 and 200),
  tipus text not null check (char_length(tipus) between 1 and 60),
  data timestamptz,
  metres double precision not null check (metres >= 0),
  pujada double precision check (pujada >= 0),
  temps_s double precision check (temps_s >= 0),
  notes text not null default '' check (char_length(notes) <= 5000),
  fitxer text not null check (char_length(fitxer) between 1 and 300), -- nom original; el contingut és al magatzem
  empremta text not null check (empremta ~ '^[0-9a-f]{64}$'),         -- SHA-256 del contingut, per no desar-la dues vegades
  tracat jsonb not null,                                              -- traçat simplificat, com Ruta.Trams
  creat timestamptz not null default now(),
  unique (usuari_id, empremta)
);

create index rutes_data on public.rutes (usuari_id, data desc);

alter table public.rutes enable row level security;

create policy "Veure les meves" on public.rutes for select to authenticated using (usuari_id = (select auth.uid()));
create policy "Afegir les meves" on public.rutes for insert to authenticated with check (usuari_id = (select auth.uid()));
create policy "Canviar les meves" on public.rutes for update to authenticated
  using (usuari_id = (select auth.uid())) with check (usuari_id = (select auth.uid()));
create policy "Esborrar les meves" on public.rutes for delete to authenticated using (usuari_id = (select auth.uid()));

revoke all on public.rutes from anon, authenticated;
grant select, insert, delete on public.rutes to authenticated;
grant update (nom, tipus, data, notes) on public.rutes to authenticated;

-- Els fitxers originals, comprimits: <usuari>/<ruta>.gz
insert into storage.buckets (id, name, public, file_size_limit) values ('rutes', 'rutes', false, 52428800);

create policy "Llegir els meus fitxers" on storage.objects for select to authenticated
  using (bucket_id = 'rutes' and (storage.foldername(name))[1] = (select auth.uid())::text);
create policy "Pujar els meus fitxers" on storage.objects for insert to authenticated
  with check (bucket_id = 'rutes' and (storage.foldername(name))[1] = (select auth.uid())::text);
create policy "Esborrar els meus fitxers" on storage.objects for delete to authenticated
  using (bucket_id = 'rutes' and (storage.foldername(name))[1] = (select auth.uid())::text);

-- Per a .github/workflows/supabase-actiu.yml: una consulta que no ensenya res i evita que el projecte es posi en pausa.
create function public.viu() returns int language sql stable set search_path = '' as 'select 1';
revoke all on function public.viu() from public;
grant execute on function public.viu() to anon, authenticated;
