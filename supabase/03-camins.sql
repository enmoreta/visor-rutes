-- Els camins (trossos de recorregut per comparar) i les vegades que hi passa cada ruta. Executar-ho un cop, després de 02-punts.sql.

create table public.camins (
  id uuid primary key default gen_random_uuid(),
  usuari_id uuid not null default auth.uid() references auth.users (id) on delete cascade,
  nom text not null check (char_length(btrim(nom)) between 1 and 200),
  punts text not null check (char_length(punts) <= 5000000),  -- la ruta d'on ha sortit, sencera (Services/Compacte.cs)…
  primer integer not null check (primer >= 0),                -- …i quins punts en són l'inici i el final: així es poden tornar a moure
  ultim integer not null check (ultim > primer),
  marge integer not null default 25 check (marge between 10 and 100),
  revisat boolean not null default false,                     -- ja s'ha buscat a totes les rutes que hi havia
  creat timestamptz not null default now(),
  unique (id, usuari_id)
);

alter table public.rutes add column buscada boolean not null default false;  -- ja s'hi han buscat els camins
alter table public.rutes add unique (id, usuari_id);
grant update (buscada) on public.rutes to authenticated;

-- Les claus porten l'usuari perquè ningú pugui lligar una passada amb un camí o una ruta d'un altre
create table public.passades (
  usuari_id uuid not null default auth.uid() references auth.users (id) on delete cascade,
  cami_id uuid not null,
  ruta_id uuid not null,
  ordre integer not null check (ordre >= 0),                  -- una ruta pot fer el mateix camí més d'un cop
  inici timestamptz,
  temps_s double precision check (temps_s >= 0),
  metres double precision not null check (metres >= 0),
  primary key (cami_id, ruta_id, ordre),
  foreign key (cami_id, usuari_id) references public.camins (id, usuari_id) on delete cascade,
  foreign key (ruta_id, usuari_id) references public.rutes (id, usuari_id) on delete cascade
);

create index passades_ruta on public.passades (ruta_id);

alter table public.camins enable row level security;
alter table public.passades enable row level security;

create policy "Veure els meus" on public.camins for select to authenticated using (usuari_id = (select auth.uid()));
create policy "Afegir els meus" on public.camins for insert to authenticated with check (usuari_id = (select auth.uid()));
create policy "Canviar els meus" on public.camins for update to authenticated
  using (usuari_id = (select auth.uid())) with check (usuari_id = (select auth.uid()));
create policy "Esborrar els meus" on public.camins for delete to authenticated using (usuari_id = (select auth.uid()));

create policy "Veure les meves" on public.passades for select to authenticated using (usuari_id = (select auth.uid()));
create policy "Afegir les meves" on public.passades for insert to authenticated with check (usuari_id = (select auth.uid()));
create policy "Esborrar les meves" on public.passades for delete to authenticated using (usuari_id = (select auth.uid()));

revoke all on public.camins, public.passades from anon, authenticated;
grant select, insert, delete on public.camins, public.passades to authenticated;
grant update (nom, primer, ultim, marge, revisat) on public.camins to authenticated;

notify pgrst, 'reload schema';
