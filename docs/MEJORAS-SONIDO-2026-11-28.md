# Sonido y controles del escáner

La candidata local actual es `ApptaScanner-1.6.17-candidate.7.exe` en `artifacts/scanner/candidates/`. El ejecutable distribuido 1.6.16 y su manifiesto permanecen intactos.

- Icono de altavoz integrado con el fondo, sin borde cuadrado y con esquinas redondeadas al silenciar.
- Barra de volumen de 0 a 100 %, con indicador de nivel y control por teclado.
- Volumen aplicado al anuncio que ya se está reproduciendo, sin reiniciarlo. Se usa el identificador de la salida de esa reproducción, sin cambiar el volumen maestro de Windows.
- El botón de silencio detiene el anuncio; volver a activarlo habilita los siguientes anuncios. El nivel 0 silencia la reproducción y permite recuperar el nivel mientras sigue avanzando.
- Controles de sonido separados de la barra de progreso y de las acciones inferiores; cierre de sesión rojo y redondeado.
- Los sonidos del sistema pueden seguir silenciados o dirigidos a otro dispositivo: el control de APPTA no modifica esa configuración.

La presentación mantiene los controles en `apps/scanner/src/presentation`; la reproducción nativa se implementa en `apps/scanner/src/infrastructure/desktop/NativeWavePlayer.cs`. La compilación incluye explícitamente este archivo. No se incorporan paquetes externos para audio.

Verificación: 379 pruebas de regresión aprobadas; comprobación real de reproducción Windows con niveles 15, 60, 0 y 30 % sobre el mismo flujo; revisión visual en la ventana mínima. La comprobación de Windows verifica que las operaciones se aceptan, no garantiza la percepción auditiva del usuario.

```powershell
python apps/scanner/build.py --test
python apps/scanner/build.py --audio-smoke
```

La segunda orden reproduce una muestra corta. La publicación de una nueva distribución y su firma corporativa son pasos independientes de subir el código al repositorio.
