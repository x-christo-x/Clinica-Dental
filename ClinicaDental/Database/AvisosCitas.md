# Avisos de citas

Ejecuta NotificacionesCitas.sql en Supabase antes de desplegar. Agrega la preferencia de WhatsApp y el tipo de aviso a las tablas existentes.

El proceso de la aplicación revisa cada minuto las citas confirmadas del día y los avisos pendientes. Las confirmaciones y cancelaciones se encolan al cambiar el estado desde recepción. Los avisos fallidos se reintentan hasta cinco veces. El paciente o responsable puede autorizar WhatsApp en su portal.

## Gmail en Render

Para Render gratuito usa la API de Gmail. Configura estas variables en Environment del servicio.

| Variable | Valor |
| --- | --- |
| GMAIL_USER | Correo Gmail de la clínica |
| GMAIL_CLIENT_ID | ID del cliente OAuth de Google Cloud |
| GMAIL_CLIENT_SECRET | Secreto del cliente OAuth |
| GMAIL_REFRESH_TOKEN | Token obtenido al autorizar el envío de Gmail |

Habilita Gmail API en Google Cloud y crea un cliente OAuth. Autoriza la cuenta de la clínica con el permiso `https://www.googleapis.com/auth/gmail.send` y acceso sin conexión para obtener el token de actualización. Si la pantalla de consentimiento está en modo de prueba, Google puede limitar la vigencia del token. Consulta la guía de autorización de Gmail para completar la configuración.

En un servicio que permita SMTP también se puede configurar GMAIL_USER y GMAIL_APP_PASSWORD. Render gratuito bloquea el puerto 587.

## WhatsApp

Configura una cuenta de WhatsApp Business Cloud y estas variables en Render.

| Variable | Valor |
| --- | --- |
| WHATSAPP_TOKEN | Token de acceso de la integración Business |
| WHATSAPP_PHONE_ID | Identificador del número en Meta |
| WHATSAPP_API_VERSION | Versión habilitada de Graph API, con prefijo v |
| WHATSAPP_LANGUAGE | Código de idioma aprobado, por defecto es |

Crea y aprueba en Meta las plantillas de utilidad siguientes. El nombre y el idioma deben coincidir con los configurados.

- cita_confirmada con parámetros de nombre, fecha y hora.
- cita_cancelada con parámetros de nombre, fecha y hora.
- cita_hoy con parámetros de nombre y hora.

Puedes cambiar los nombres mediante WHATSAPP_TEMPLATE_CONFIRMED, WHATSAPP_TEMPLATE_CANCELLED y WHATSAPP_TEMPLATE_TODAY. El número del paciente o responsable debe incluir el prefijo internacional. Para números bolivianos de ocho dígitos se agrega 591.

Los proveedores pueden cobrar por los mensajes de WhatsApp y aplicar límites de envío. El proceso necesita que la aplicación esté activa. Un servicio gratuito que se suspende puede retrasar avisos del día.

Documentación oficial

- https://developers.google.com/workspace/gmail/api/guides/sending
- https://developers.google.com/workspace/gmail/api/auth/web-server
- https://developers.facebook.com/documentation/business-messaging/whatsapp/overview/
- https://render.com/docs/outbound-connections
