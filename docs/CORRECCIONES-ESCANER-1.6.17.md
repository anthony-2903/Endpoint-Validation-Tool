# Correcciones del escáner 1.6.17 candidata

Preparación local del 15 de noviembre de 2026. Se aplicaron las cuatro correcciones solicitadas: evidencia completa, verificación del software base, comparación exacta de edición y tiempos de espera. La candidata no se publicó ni reemplaza el EXE distribuido. Esta revisión y sus pruebas no constituyen una certificación de seguridad.

## Candidata y compatibilidad

- Archivo: `Endpoint-Validation-Tool-main/candidates/ApptaScanner-1.6.17-candidate.1.exe`.
- Ensamblado y versión de archivo: 1.6.17.0; versión informativa: 1.6.17-candidate.1.
- SHA-256: `30b38a4201de5d8113442090466d9834956a6007584d8c77035fad5dcada94d9`.
- Baseline integrado: 1.6.16. Se conserva su contenido y hash; identifica la política, independientemente de la versión del programa que la evalúa.
- El EXE original `Endpoint-Validation-Tool-main/ApptaScanner.exe` conserva SHA-256 `43fe8d72214f2fb3846f164417cc1467b775dc2987c871d4acbd715505652dc3`.

La web sigue distribuyendo el EXE original. Para una promoción posterior deben acordarse la identificación del paquete y las comprobaciones de publicación. No utilizar el proceso de preparación estándar para esta revisión si se quiere conservar el EXE original, porque ese proceso recompila su ruta habitual. La candidata usa su configuración integrada sin necesitar un archivo externo; si se proporciona uno, tiene que coincidir exactamente con su recurso integrado.

## Evidencia completa

`EvidenceStore.PublishRun` escribe en una carpeta nueva con sufijo `.incomplete`. `CreateEvidence` genera primero el PDF, después los otros archivos. Se calculan y verifican los hashes y se escribe `Completion.json`. Solo entonces se renombra la carpeta dentro del mismo directorio para publicar el conjunto completo. La interfaz recibe las rutas finales después de ese paso.

Un error mantiene la carpeta provisional fuera de los reportes listos. Un fallo de PDF no deja un JSON aprobado; si falla una fase posterior, cualquier archivo parcial permanece identificado como incompleto. Los reintentos crean una revisión nueva y no sobrescriben reportes anteriores, incluso si están bloqueados. Los consumidores de las evidencias nuevas deben exigir carpeta final y `EvidenceStore.IsCompleteRun`, no inferir finalización por la presencia aislada de Resultado.json o Reporte.pdf.

`Completion.json` y los hashes detectan cambios frente a esa copia; no constituyen una firma ni una custodia central. La hora sigue siendo la del equipo. Los reportes antiguos permanecen accesibles como historial y no se convierten automáticamente al formato nuevo.

## Verificación del software base

La lectura de HKLM/HKCU reutiliza un inventario que conserva errores y distingue entradas por usuario. La coincidencia de nombre en el registro ya no basta para aprobar un requisito.

El verificador comprueba un ejecutable esperado para el producto, en una ruta local de unidad fija, sin enlaces de directorio. Lee ProductName y versión del archivo sin ejecutarlo y compara la versión del binario, en lugar de confiar en DisplayVersion del registro. Rechaza rutas remotas/de dispositivo, streams alternativos, recorridos `..`, argumentos y nombres de instalador. Una ubicación explícita no puede sustituirse silenciosamente por otra instalación.

Hay ubicaciones y nombres de binario acotados para las once aplicaciones del baseline. DisplayIcon puede aportar una ruta de lectura, pero no se ejecuta ni se acepta si señala otro ejecutable o sale de una ubicación de instalación explícita. Si la entrada no aporta una ubicación, se inspeccionan ubicaciones conocidas de Program Files. No se recorre el disco completo.

Cuando falta evidencia suficiente, el resultado es NO EVALUADO; un inventario completo sin registro del producto requerido conserva FALLA. Las instalaciones por usuario no acreditan por sí solas el software del destinatario y quedan pendientes de revisión. Paquetes MSIX o instalaciones de fabricantes que no expongan un binario verificable necesitan ampliar y probar su detector; esto puede afectar especialmente a Teams. No debe sustituirse NO EVALUADO por OK para reducir esas incidencias.

La comprobación acredita presencia y metadatos del producto, no una prueba funcional ni autenticidad criptográfica del editor. No cambia la comprobación de agentes ni añade integración con consolas. Las variantes de instalación deben probarse en laboratorio con los paquetes corporativos reales antes del piloto.

## Comparación exacta de Windows

Se obtiene EditionID del registro y se compara de forma exacta. Se admiten alias explícitos, por ejemplo Pro → Professional y Pro Education → ProfessionalEducation. Pro no acepta ProfessionalEducation ni ProfessionalN. Si se exige una edición y no puede leerse su identificador, queda NO EVALUADO. Un UBR que no se puede leer deja de convertirse implícitamente en cero.

Las versiones mínimas corporativas siguen siendo las del baseline existente. Esta corrección no inventa una política de ediciones o builds.

## Tiempos de espera

Las tres consultas WMI iniciales tienen timeout de proveedor de cinco segundos y la etapa completa de identificación tiene un límite de espera de quince segundos, en carga, escaneo y revalidación. La interfaz deshabilita el inicio mientras carga esos datos. Los objetos WMI consultados se liberan al terminar su lectura.

Los controles conservan el plazo del baseline. La consulta STA de Windows Update también tiene un plazo explícito. Una llamada nativa que continúa después del timeout permanece registrada y bloquea escaneos superpuestos hasta que termine; no se utiliza Thread.Abort. Si el proveedor nunca retorna, se indica que debe cerrarse y reiniciarse el escáner. El timeout limita la espera, pero no puede garantizar cancelar una API que no soporta cancelación.

## Validación

- 360 pruebas de regresión satisfactorias: 315 existentes y 45 nuevas, incluyendo publicación incompleta, colisión de destino, conservación de historial, entradas falsas, instaladores, versiones infladas, perfiles por usuario, ediciones y consultas bloqueadas.
- Compilación independiente de la candidata completada correctamente.
- Carga y validación repetida de su baseline integrado sin JSON externo, mediante `check_standalone_release.py`.
- Probes contra EXE original y candidata: la entrada de software con ubicación inexistente deja de seleccionarse; Pro Education falla frente a Pro; un fallo de escritura de PDF no deja JSON aprobado ni revisión publicada.
- SHA-256 del EXE original comprobado sin cambios.

Evidencias: `auditoria-escaner-2026-11-15/correcciones-regresion.log` y `auditoria-escaner-2026-11-15/correcciones-probes.json`. La auditoría inicial se conserva en su informe y archivos originales.

```powershell
python Endpoint-Validation-Tool-main/build.py --test
python Endpoint-Validation-Tool-main/build.py --output Endpoint-Validation-Tool-main/candidates/ApptaScanner-1.6.17-candidate.1.exe
python Tools/Diagnostics/check_standalone_release.py Endpoint-Validation-Tool-main/candidates/ApptaScanner-1.6.17-candidate.1.exe
```

La compilación y las pruebas no ejecutan el escaneo real ni cambian cuentas, cifrado o redes. La candidata no está firmada y aún requiere validación en laboratorio con las instalaciones corporativas y el proceso de autorización correspondiente.
