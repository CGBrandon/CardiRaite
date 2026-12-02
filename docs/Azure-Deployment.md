# Despliegue de Cardi Raite en Azure

Arquitectura recomendada para producción:

- Azure App Service para `CardiRaite.Api`.
- Azure SQL Database para los datos transaccionales.
- Azure Key Vault para la cadena SQL, JWT y SMTP.
- Azure SignalR Service si se usan dos o más instancias de App Service.
- Application Insights para errores, latencia, dependencias y disponibilidad.

## App Service

Configurar:

- Runtime: .NET 10.
- `ASPNETCORE_ENVIRONMENT=Production`.
- HTTPS Only: activado.
- Always On: activado.
- Health check path: `/health`.
- Deployment slot: `staging` para validar antes de producción.
- Escalado inicial: 2 instancias; ajustar con pruebas de carga y métricas.

App Settings mínimos:

```text
ConnectionStrings__DefaultConnection=@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/SqlConnection)
Jwt__Key=@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/JwtKey)
Jwt__Issuer=CardiRaite
Jwt__Audience=CardiRaite
Jwt__ExpiraEnMinutos=60
Smtp__Host=@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/SmtpHost)
Smtp__Puerto=587
Smtp__Usuario=@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/SmtpUser)
Smtp__Clave=@Microsoft.KeyVault(SecretUri=https://<vault>.vault.azure.net/secrets/SmtpPassword)
Smtp__Remitente=Cardi Raite <noreply@dominio-real>
Smtp__NombreRemitente=Cardi Raite
Smtp__UsarSsl=true
Cors__AllowedOrigins__0=https://<dominio-real>
```

No subir secretos a `appsettings.json`, `appsettings.Development.json`, el repositorio ni los logs.
Activar la identidad administrada del App Service y asignarle en Key Vault el rol
`Key Vault Secrets User`; sin ese permiso las referencias `@Microsoft.KeyVault(...)`
no se resolverán y la aplicación debe fallar al arrancar.

## Azure SQL

- Usar identidad administrada del App Service para acceder a SQL cuando sea posible.
- Activar firewall solo para los servicios/IP necesarios.
- Activar auditoría y alertas de almacenamiento/conexiones.
- Crear `CardiRaiteDb` desde **Azure Portal → SQL databases → Create**, o ejecutar
  `database/01_RecrearBaseAzure.sql` conectado a `master` mediante SSMS/VS Code
  si la base anterior puede eliminarse.
  El Query Editor del portal no permite conectarse a `master`.
- Después abrir Query Editor sobre `CardiRaiteDb` y ejecutar una sola vez
  `database/CardiRaite.sql`.
- Azure SQL requiere separar la creación de la base y el DDL del esquema en dos conexiones.
- Ejecutar las migraciones como paso controlado del pipeline, no al arrancar la aplicación.
- `CardiRaite.sql` ya incluye los índices de producción y las migraciones; no ejecutar otro script de índices.
- Verificar backups automáticos y retención antes de abrir el sitio.

## SignalR

Con una sola instancia puede funcionar el hub integrado. Para escalar horizontalmente,
configurar Azure SignalR Service y cambiar la aplicación para usar el servicio administrado;
sin ese backplane, los usuarios conectados a instancias distintas no compartirán grupos ni eventos.

## Validación antes de producción

1. Desplegar a `staging`.
2. Ejecutar el escenario `tests/load/k6-pwa.js` contra staging.
3. Ejecutar `tests/verify-azure.ps1 -BaseUrl https://<staging>` y, si procede,
   añadir `-TestEmail` y `-TestPassword` solo desde variables seguras de la consola.
4. Revisar errores 5xx, p95 de latencia, conexiones SQL y memoria.
5. Probar registro, correo, login, reserva, aceptación/rechazo, cancelación y chat con dos usuarios.
6. Confirmar `/health` y una alerta de disponibilidad.
7. Promover el slot solo si no hay errores críticos.
