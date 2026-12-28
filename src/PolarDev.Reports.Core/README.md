# PolarDev.Reports.Core

Dominio de **PolarReports**: definición de informes, catálogo de fuentes y campos, validación, expresiones,
formato condicional y contratos (`IReportSource`, `IReportRenderer`).

Sin EF Core, sin ASP.NET y sin renderizadores: se puede embeber en cualquier app .NET.

**Licencia:** AGPL-3.0-only. Un servicio que use esta librería por red debe ofrecer su código a los usuarios.
Ver `LICENSE` en la raíz del repositorio.

Pieza base de **PolarReports**: dominio de definición, catálogo, validación y contratos. Para instalar el motor completo en consola o worker usá `PolarDev.Reports`; en ASP.NET Core, `PolarDev.Reports.AspNetCore`.
