# Publicar PolarReports en nuget.org

Los cuatro `PackageId` fueron verificados libres en nuget.org: `PolarDev.Reports.Core`, `.Engine`, `.Export` y
`.AspNetCore`. La versión actual es `0.1.0`.

## 1. Cuenta y API key (una sola vez)

1. Crear cuenta en <https://www.nuget.org/users/account/LogOn> y verificar el email.
2. Activar la verificación en dos pasos si nuget.org la pide para publicar.
3. En <https://www.nuget.org/account/apikeys>, crear una API key:
   - **Name:** `polarreports-publish`
   - **Expiration:** 90 días o lo que se prefiera
   - **Scopes:** `Push new packages and package versions`
   - **Glob/pattern:** `PolarDev.Reports.*`
4. Copiar la key: nuget.org solo la muestra una vez.

La key **no** se guarda en el repo. Se pasa por variable de entorno:
`export NUGET_API_KEY='...'`.

## 2. Empaquetar y subir

```bash
cd ~/dev/active/polarreports
export PATH="$HOME/dev/active/valida-gestor-documental/.tools/dotnet:$PATH"

dotnet pack PolarReports.slnx -c Release -o nupkg

# En orden: primero Core, después las dependencias y al final AspNetCore.
dotnet nuget push nupkg/PolarDev.Reports.Core.0.1.0.nupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
dotnet nuget push nupkg/PolarDev.Reports.Engine.0.1.0.nupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
dotnet nuget push nupkg/PolarDev.Reports.Export.0.1.0.nupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
dotnet nuget push nupkg/PolarDev.Reports.AspNetCore.0.1.0.nupkg \
  --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json
```

El feed puede tardar unos minutos en indexar. Para comprobar después:

```bash
curl -s "https://azuresearch-usnc.nuget.org/query?q=packageid:PolarDev.Reports.Core&take=1"
```

## 3. Desde otro proyecto

```xml
<PackageReference Include="PolarDev.Reports.Core" Version="0.1.0" />
<PackageReference Include="PolarDev.Reports.Engine" Version="0.1.0" />
<PackageReference Include="PolarDev.Reports.Export" Version="0.1.0" />
<PackageReference Include="PolarDev.Reports.AspNetCore" Version="0.1.0" />
```

`nupkg/` está en `.gitignore`: los paquetes generados no se versionan.
