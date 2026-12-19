# EVAK — Simulador XR de Evacuación ante Incendios

**EVAK** es una experiencia inmersiva de Realidad Virtual (XR) desarrollada en **Unity 6 (URP)** con **XR Interaction Toolkit** y **OpenXR**, diseñada para simular un protocolo de respuesta y evacuación ante un incendio dentro de una oficina.

El jugador debe controlar los focos de incendio con un extintor físico, despejar escombros, liberar y guiar a los trabajadores atrapados mediante comandos de voz (o controles alternativos) y llevar a todos a salvo hacia la zona segura en el exterior antes de quedarse sin oxígeno.

---

## Características Principales

### 1. Cinemática Narrativa y Guías en World Space
- **Cinemática inicial** (`StoryIntroCinematic`): secuencia narrativa de 5 escenas en pantalla VR con transiciones suaves de parpadeo/cierre de ojos (se reproduce al primer ingreso de la sesión).
- **Paneles interactivos de introducción, derrota y victoria** (`PlayerSmokeHealthHUD`): interfaz en World Space compatible con rayos XR, incluyendo reinicio completo del escenario sin recargar escena.

### 2. Extintor Interactivo con Física y Carga Finita
- **Control realista** (`ExtinguisherController`, `ExtinguisherNozzlePhysics`): manguera y boquilla articuladas con física angular por presión interna, retroceso y caída natural por gravedad al detener el chorro.
- **Modo alternar con tecla `F`**: en PC / XR Device Simulator, presionar **`F`** una vez activa el chorro continuo sin necesidad de mantener la tecla presionada; volver a presionar **`F`** apaga el extintor y mantiene **congelada la carga restante del líquido**. En visores VR reales también responde al gatillo físico del mando.
- **Agotamiento progresivo y HUD flotante**: barra de carga química sobre el extintor (`QUÍMICO %`, `BAJA PRESIÓN`, `VACÍO`), sonido espacial 3D en bucle continuo y reducción progresiva de alcance, fuerza y tono al bajar del 30 % de presión.

### 3. Incendios Dinámicos y Propagación
- **Extinción progresiva y rebrote** (`ExtinguishableFire`): cada foco reduce escala, luz, emisión y sonido proporcionalmente al chorro del extintor; si se deja parcialmente apagado, las llamas pueden reavivarse. Además, cada fuego activo recorta el NavMesh para que los NPCs lo rodeen.
- **Propagación temporal** (`FireSpreadManager`): los incendios sin atender pueden generar nuevos focos cercanos si el jugador demora en controlarlos.

### 4. Supervivencia: Humo, Oxígeno y Feedback Sensorial
- **Sistema de oxígeno y daño térmico** (`PlayerSmokeHealthHUD`, `PlayerDangerFeedback`): el humo interior drena progresivamente el oxígeno del jugador (con tos cada 25 % perdido y recuperación al salir al exterior), sumando daño por cercanía o contacto directo con las llamas.
- **Efectos de peligro crítico**: latido cardíaco acelerado, viñeta pulsante roja/naranja en cámara y efecto de cierre de ojos (*blackout*) cuando el oxígeno cae a niveles críticos.
- **Alarma y cronómetro**: detector de humo activo en techo (`SmokeDetectorAlarm`) y cronómetro digital LED de 7 segmentos en el HUD para medir el tiempo total de evacuación.

### 5. Rescate de Supervivientes con IA y Comandos de Voz
- **Puerta bloqueada y liberación** (`SurvivorRoomDoor`, `EvacuationDebrisItem`): los trabajadores esperan atrapados en la sala de reuniones bloqueada por obstáculos movibles; al despejar el paso y abrir la puerta, se habilita la ruta en el NavMesh.
- **Comandos de voz offline en español** (`NPCVoiceCommandListener`): reconocimiento local de frases como **`"Vamos"`**, **`"Síganme"`**, **`"Vengan"`** para que los supervivientes sigan al jugador en formación, y **`"Esperen"`** / **`"Quietos"`** para detenerlos. Incluye respaldo por teclado (`V` / `P`) y botones de mandos Meta Quest (`A` / `X`) con respuesta háptica.
- **Comportamiento reactivo** (`EvacuationNPCController`, `EvacuationNPCGroupManager`, `NPCFireReaction`, `NPCSpeechBubble`): navegación NavMesh, reacciones ante llamas/humo y globos de diálogo 3D contextuales.

### 6. Salida de Emergencia, Entorno Exterior y Orientación
- **Puerta de salida antipánico** (`EmergencyExitDoor`): barra antipánico interactiva que abre hacia la calle exterior con separación de iluminación interior oscuro / exterior diurno.
- **Zona Meta** (`EvacuationGoalZone`): punto de evacuación (`¡META!`) que verifica la llegada del jugador junto con los supervivientes rescatados para completar la misión.
- **Checklist y Brújula XR** (`PCObjectivesHUD`, `PCObjectiveCompass`): seguimiento en tiempo real de objetivos pendientes (fuegos, escombros y supervivientes) y flecha direccional con distancia en metros.

### 7. Optimización para VR
- **Escalado adaptativo de partículas** (`AdaptiveParticleQuality`) y **gestión de rendimiento por distancia en fuegos** (`FirePerformanceManager`) para mantener fluidez frente al *overdraw* de humo y llamas.
- **Estabilidad de movimiento XR** (`XRCharacterControllerGuard`) para desplazamiento fluido y prevención de colisiones bruscas.

---

## Flujo de la Misión

1. Observa la cinemática inicial y revisa el briefing de misión.
2. Ubica y recoge el **extintor** en su soporte de pared (guiado por la señalética y la brújula).
3. **Apaga todos los focos de incendio** antes de que se propaguen.
4. **Despeja los escombros** y retira el obstáculo que bloquea la puerta de la sala de reuniones.
5. **Llama a los supervivientes** por voz (`"¡Síganme!"` / `"¡Vamos!"`) o con el botón/tecla de respaldo.
6. Abre la **Salida de Emergencia** y guía a todo el grupo hasta el punto **`¡META!`** en el exterior.

---

## Controles

| Acción | Visor VR (Meta Quest / OpenXR) | PC (XR Device Simulator) |
| :--- | :--- | :--- |
| **Moverse** | Joystick izquierdo | `W` `A` `S` `D` |
| **Mirar / Girar** | Movimiento de cabeza / Joystick derecho | Clic derecho + arrastrar ratón / `Q` `E` |
| **Manipular mano izq. / der.** | Movimiento directo de mandos | Mantener `Shift Izq.` / `Espacio` + ratón |
| **Agarrar extintor / escombros / puertas** | Botón Grip | `Shift Izq.` o `Espacio` + Clic izquierdo (o `G`) |
| **Encender / Apagar extintor (Alternar)** | Gatillo (Trigger) mientras se sostiene | Tecla **`F`** (1 toque enciende, otro toque apaga y congela la carga) |
| **Llamar supervivientes (`¡Síganme!`)** | Voz (`"Vamos"`, `"Síganme"`) o botón `A` / `X` | Voz o tecla **`V`** |
| **Detener supervivientes (`¡Esperen!`)** | Voz (`"Esperen"`, `"Quietos"`) | Voz o tecla **`P`** |

---

## Tecnologías y Requisitos

- **Motor**: Unity `6000.6.3f1` (Unity 6)
- **Pipeline gráfico**: Universal Render Pipeline (`URP 17.6.0`)
- **Framework XR**:
  - `XR Interaction Toolkit 3.6.1` (con `XR Device Simulator`)
  - `OpenXR Plugin 1.18.0`
  - `XR Plugin Management 4.7.0`
  - `XR Hands 1.9.0`
- **Otros paquetes clave**: `Input System 1.20.0`, `AI Navigation 2.0.14`, `TextMeshPro / uGUI`

---

## Estructura del Proyecto

```text
evak/
├── Assets/
│   ├── Scenes/
│   │   ├── EC_XR_VelasqueVeranoCarlosAntonio.unity   # Escena principal del simulador
│   │   └── NavMesh/                                  # Malla de navegación precalculada
│   ├── Scripts/
│   │   ├── ExtinguisherController.cs                 # Control, carga y tecla F del extintor
│   │   ├── ExtinguisherNozzlePhysics.cs              # Física angular de manguera y boquilla
│   │   ├── ExtinguishableFire.cs                     # Extinción progresiva, rebrote y calor
│   │   ├── FireSpreadManager.cs                      # Propagación dinámica de incendios
│   │   ├── PlayerSmokeHealthHUD.cs                   # Oxígeno, blackout, cronómetro y paneles VR
│   │   ├── PlayerDangerFeedback.cs                   # Latido cardíaco y viñetas de peligro
│   │   ├── StoryIntroCinematic.cs                    # Cinemática narrativa inicial
│   │   ├── EvacuationNPCController.cs                # IA individual de supervivientes
│   │   ├── EvacuationNPCGroupManager.cs              # Coordinación grupal de rescate
│   │   ├── NPCVoiceCommandListener.cs                # Reconocimiento de voz y respaldos VR/PC
│   │   ├── NPCFireReaction.cs / NPCSpeechBubble.cs   # Reacciones y globos de diálogo 3D
│   │   ├── SurvivorRoomDoor.cs / EmergencyExitDoor.cs# Puertas interactivas y barra antipánico
│   │   ├── EvacuationDebrisItem.cs                   # Escombros agarrables con física
│   │   ├── EvacuationGoalZone.cs                     # Punto meta y condición de victoria
│   │   ├── PCObjectivesHUD.cs / PCObjectiveCompass.cs# Lista de objetivos y brújula XR
│   │   ├── SmokeDetectorAlarm.cs                     # Alarma de detector de humo
│   │   ├── AdaptiveParticleQuality.cs                # Presupuesto dinámico de partículas VR
│   │   ├── FirePerformanceManager.cs                 # Optimización por distancia de fuegos
│   │   └── XRCharacterControllerGuard.cs             # Estabilidad de colisiones y locomoción XR
│   ├── Materials/                                    # Materiales y señalética del extintor
│   ├── Audio/                                        # Efectos de sonido (extintor, tos, alarmas, llamas)
│   └── images/                                       # Ilustraciones de la cinemática y señalética
├── Packages/                                         # Dependencias UPM (manifest.json)
└── ProjectSettings/                                  # Configuración de Unity, XR y URP
```

---

## Cómo Ejecutar el Proyecto

1. Clona el repositorio:
   ```bash
   git clone https://github.com/AntonioVelaV7/evak.git
   ```
2. Abre la carpeta del proyecto desde **Unity Hub** usando **Unity `6000.6.3f1`** (o una versión compatible de Unity 6).
3. Abre la escena principal:
   ```text
   Assets/Scenes/EC_XR_VelasqueVeranoCarlosAntonio.unity
   ```
4. Presiona **Play** en el Editor:
   - Si tienes un visor VR conectado (OpenXR / Meta Quest Link), podrás jugar directamente en VR.
   - Si pruebas en PC sin visor, utiliza el **XR Device Simulator** incluido en la escena con los controles de teclado y ratón indicados arriba.
