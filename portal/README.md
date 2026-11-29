# Diyaarinta database-ka Student Portal

Mashruucu wuxuu ASP.NET Core Identity ugu isticmaalaa username/password. Password-ka waxa loo kaydiyaa hash ahaan, mana jiro isdiiwaangelin furan; maamulka ayaa sameeya koontooyinka ardayda oo ku xira fasal.

Marka app-ka maxalliga ah la bilaabayo, wuxuu `.env` ka raadiyaa galka uu ka bilaabmay iyo galalka waalidka. Ku buuxi qiimayaasha deegaankaaga gudaha `.env`; faylkaas Git waa laga qariyey. Environment variables horay u jiray ayaa ka mudnaan badan `.env`.

## Tables-ka

Waxaa jira lix table oo portal-ka u gaar ah:

- `Classes`
- `Students`
- `Subjects`
- `AcademicTerms`
- `Assessments`
- `Marks`

Identity wuxuu sameeyaa toddoba table oo users iyo roles ah: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, iyo `AspNetRoleClaims`. EF Core wuxuu intaa ku daraa `__EFMigrationsHistory` oo uu ku diiwaangeliyo migrations-ka.

Arday kasta waxa uu ku xiran yahay hal koonto. Dhibic kastaa waxay ku xiran tahay arday iyo imtixaan; ardaygu hal imtixaan hal dhibic ayuu ku leeyahay. Ardaygu waxa uu arkaa oo keliya dhibcaha koontadiisa ku xiran, bogagga maamulka-na waxa geli kara role-ka `Admin`.

## Ku xidh Supabase oo samee tables-ka

Beddel password-kii database-ka ee hore chat-ka loogu wadaagay. Ku kaydi connection string-ka cusub User Secrets, hana gelin `appsettings.json`:

```powershell
dotnet user-secrets set "ConnectionStrings:Supabase" "Host=<supabase-db-host>;Port=5432;Database=postgres;Username=postgres;Password=<new-password>;SSL Mode=Require;Trust Server Certificate=true" --project portal\portal.csproj
dotnet user-secrets set "BootstrapAdmin:Username" "<admin-username>" --project portal\portal.csproj
dotnet user-secrets set "BootstrapAdmin:Password" "<strong-admin-password>" --project portal\portal.csproj
```

Password-ka maamulka koowaad waa inuu leeyahay ugu yaraan 8 xaraf, xaraf weyn, xaraf yar, tiro iyo calaamad. Marka migration-ka la mariyo oo app-ku bilaabmo, wuxuu samaynayaa roles-ka `Admin` iyo `Student`, iyo koontada maamulka koowaad.

```powershell
dotnet tool restore
dotnet ef database update --project portal\portal.csproj --startup-project portal\portal.csproj
dotnet run --project portal\portal.csproj
```

Bedel ahaan, `Database/PortalSchema.sql` ku orod Supabase SQL Editor halkii aad ka isticmaali lahayd `dotnet ef database update`. Ha adeegsan labada habba database hore loo migration-gareeyay.

Production-ka ku kaydi `ConnectionStrings__Supabase`, `BootstrapAdmin__Username`, iyo `BootstrapAdmin__Password` sida deployment secrets. Ha gelin connection string-ka JavaScript ama browser-ka.

## Deploy gareynta Render

Mashruucu wuxuu leeyahay `Dockerfile` iyo `render.yaml` oo Render Blueprint ah. Ka hor deploy-ga koowaad:

1. Supabase ku samee ama dooro database-ka, kadibna migration-ka ka mari kombiyuutarkaaga adigoo isticmaalaya connection string-ka cusub ee User Secrets:

   ```powershell
   dotnet tool restore
   dotnet ef database update --project portal\portal.csproj --startup-project portal\portal.csproj
   ```

   Hubi in database-kaagu oggol yahay isku xirka Render. Haddii Supabase direct connection-ku IPv4 ku shaqayn waayo, isticmaal connection string-ka Supabase Session Pooler.
2. Mashruuca ku riix GitHub/GitLab oo Render ka dooro **New > Blueprint**, kadibna xulo repository-ga. Render wuxuu adeegga ka dhisayaa `Dockerfile`-ka.
3. Marka Blueprint-ku codsado variables-ka qarsoon, geli:
   - `ConnectionStrings__Supabase`: PostgreSQL connection string-ka Supabase (ku dar SSL).
   - `BootstrapAdmin__Username`: username gaar ah oo maamulka koowaad ah.
   - `BootstrapAdmin__Password`: password adag oo aan meel kale lagu isticmaalin.

Ha ku darin qiimayaashan `render.yaml` ama Git. Render wuxuu adeegga ugu xiraa HTTPS; database-ka iyo maamulka koowaadna waa in la diyaariyaa ka hor inta adeeggu bilaaban.
