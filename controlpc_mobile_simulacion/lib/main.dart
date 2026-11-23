
import 'dart:async';
import 'package:flutter/material.dart';


import 'servicios/emparejamiento.dart';

const Color fondo = Color(0xFF0B1220);
const Color panel = Color(0xFF142638);
const Color menu = Color(0xFF111E2D);
const Color verde = Color(0xFF16A34A);
const Color verdeClaro = Color(0xFF4ADE80);
const Color texto = Color(0xFFF8FAFC);
const Color textoSecundario = Color(0xFF94A3B8);

void main() {
  runApp(const ControlPC());
}

class ControlPC extends StatelessWidget {
  const ControlPC({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      debugShowCheckedModeBanner: false,
      title: 'ControlPC',
      theme: ThemeData(
        brightness: Brightness.dark,
        scaffoldBackgroundColor: fondo,
        colorScheme: ColorScheme.fromSeed(
          seedColor: verde,
          brightness: Brightness.dark,
        ),
        appBarTheme: const AppBarTheme(
          backgroundColor: fondo,
          foregroundColor: texto,
          elevation: 0,
        ),
        cardTheme: CardThemeData(
          color: panel,
          elevation: 0,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(16),
          ),
        ),
      ),
      home: const Inicio(),
    );
  }
}

class Inicio extends StatefulWidget {
  const Inicio({super.key});

  @override
  State<Inicio> createState() => _InicioState();
}

class _InicioState extends State<Inicio> {
  final emparejamiento = Emparejamiento();

  List<ComputadoraVinculada> computadoras = [];
  Map<String, bool> estados = {};
  Map<String, VentanaActiva?> ventanasActivas = {};

  Timer? temporizadorVentanas;
  bool actualizandoVentanas = false;
  bool cargando = true;
  int paginaActual = 0;

  @override
  void initState() {
    super.initState();
    cargarComputadoras();

    temporizadorVentanas = Timer.periodic(
      const Duration(seconds: 3),
      (_) => cargarVentanasActivas(),
    );
  }

  Future<void> cargarComputadoras() async {
    if (!mounted) return;

    setState(() {
      cargando = true;
    });

    try {
      final lista = await emparejamiento.obtenerComputadoras();

      if (!mounted) return;

      setState(() {
        computadoras = lista;
        estados = {};
      });

      final resultados = await Future.wait(
        lista.map(
          (computadora) async => MapEntry(
            computadora.id,
            await emparejamiento.estaConectada(computadora),
          ),
        ),
      );

      if (!mounted) return;

      setState(() {
        estados = Map.fromEntries(resultados);
        cargando = false;
      });

      cargarVentanasActivas();
    } catch (error) {
      if (!mounted) return;

      setState(() {
        cargando = false;
      });
    }
  }

  Future<void> cargarVentanasActivas() async {
    if (actualizandoVentanas || computadoras.isEmpty) return;

    actualizandoVentanas = true;

    try {
      final resultados = await Future.wait(
        computadoras.map((computadora) async {
          final ventana =
              await emparejamiento.obtenerVentanaActiva(computadora);

          return MapEntry(computadora.id, ventana);
        }),
      );

      if (!mounted) return;

      setState(() {
        ventanasActivas = Map.fromEntries(resultados);
      });
    } finally {
      actualizandoVentanas = false;
    }
  }

  Future<void> agregarComputadora() async {
    await Navigator.push(
      context,
      MaterialPageRoute(
        builder: (context) => const AgregarComputadora(),
      ),
    );

    if (mounted) cargarComputadoras();
  }

  @override
  Widget build(BuildContext context) {
    final conectadas = estados.values.where((estado) => estado).length;

  

    return Scaffold(
      appBar: AppBar(
        title: Row(
          children: [
            Image.asset(
              'assets/controlpc_logo.png',
              width: 36,
              height: 36,
              errorBuilder: (context, error, stackTrace) =>
                  const Icon(Icons.desktop_windows, color: verdeClaro),
            ),
            const SizedBox(width: 10),
            Text(
              'ControlPC',
              style: const TextStyle(fontWeight: FontWeight.bold),
            ),
          ],
        ),
        actions: [
          IconButton(
            onPressed: cargarComputadoras,
            icon: const Icon(Icons.refresh),
            tooltip: 'Actualizar',
          ),
        ],
      ),
      body: IndexedStack(
        index: paginaActual,
        children: [
          pantallaInicio(conectadas),
          pantallaComputadoras(),
          pantallaAjustes(),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        backgroundColor: menu,
        indicatorColor: verde.withValues(alpha: 0.25),
        selectedIndex: paginaActual,
        onDestinationSelected: (index) {
          setState(() {
            paginaActual = index;
          });
        },
        destinations: const [
          NavigationDestination(
            icon: Icon(Icons.home_outlined),
            selectedIcon: Icon(Icons.home, color: verdeClaro),
            label: 'Inicio',
          ),
          NavigationDestination(
            icon: Icon(Icons.computer_outlined),
            selectedIcon: Icon(Icons.computer, color: verdeClaro),
            label: 'Computadoras',
          ),
          NavigationDestination(
            icon: Icon(Icons.settings_outlined),
            selectedIcon: Icon(Icons.settings, color: verdeClaro),
            label: 'Ajustes',
          ),
        ],
      ),
    );
  }

  Widget pantallaInicio(int conectadas) {
    return RefreshIndicator(
      onRefresh: cargarComputadoras,
      child: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          const Text(
            'Panel general',
            style: TextStyle(
              fontSize: 26,
              fontWeight: FontWeight.bold,
              color: texto,
            ),
          ),
          const SizedBox(height: 6),
          const Text(
            'Estado de tus computadoras',
            style: TextStyle(color: textoSecundario),
          ),
          const SizedBox(height: 24),
          Row(
            children: [
              Expanded(
                child: tarjetaResumen(
                  'Registradas',
                  '${computadoras.length}',
                  Icons.computer,
                  texto,
                ),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: tarjetaResumen(
                  'Conectadas',
                  '$conectadas',
                  Icons.wifi,
                  verdeClaro,
                ),
              ),
            ],
          ),
          const SizedBox(height: 20),
          tarjetaResumen(
            'Desconectadas',
            '${computadoras.length - conectadas}',
            Icons.wifi_off,
            Colors.orangeAccent,
          ),
          const SizedBox(height: 28),
          const Text(
            'Actividad',
            style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
          ),
          const SizedBox(height: 12),
          if (cargando)
            const Center(
              child: Padding(
                padding: EdgeInsets.all(25),
                child: CircularProgressIndicator(color: verdeClaro),
              ),
            )
          else if (computadoras.isEmpty)
            tarjetaMensaje(
              Icons.computer,
              'Todavía no hay computadoras vinculadas.',
            )
          else
            ...computadoras.where((c) => estados[c.id] == true).map((c) {
              final ventana = ventanasActivas[c.id];

              return Card(
                child: ListTile(
                  leading: const Icon(
                    Icons.desktop_windows,
                    color: verdeClaro,
                    size: 30,
                  ),
                  title: Text(c.nombre),
                  subtitle: Text(
                    ventana == null
                        ? 'Esperando actividad...'
                        : 'En uso: ${ventana.nombre}',
                    style: const TextStyle(color: textoSecundario),
                  ),
                  trailing: const Icon(
                    Icons.circle,
                    color: verdeClaro,
                    size: 12,
                  ),
                ),
              );
            }),
        ],
      ),
    );
  }

  Widget pantallaComputadoras() {
    return RefreshIndicator(
      onRefresh: cargarComputadoras,
      child: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          const Text(
            'Mis computadoras',
            style: TextStyle(fontSize: 25, fontWeight: FontWeight.bold),
          ),
          const SizedBox(height: 6),
          const Text(
            'Administrá tus equipos vinculados',
            style: TextStyle(color: textoSecundario),
          ),
          const SizedBox(height: 20),
          SizedBox(
            width: double.infinity,
            child: ElevatedButton.icon(
              style: ElevatedButton.styleFrom(
                backgroundColor: verde,
                foregroundColor: Colors.white,
                padding: const EdgeInsets.all(15),
              ),
              onPressed: agregarComputadora,
              icon: const Icon(Icons.add),
              label: const Text('Agregar computadora'),
            ),
          ),
          const SizedBox(height: 20),
          if (cargando)
            const Center(child: CircularProgressIndicator())
          else if (computadoras.isEmpty)
            tarjetaMensaje(
              Icons.computer,
              'Todavía no hay computadoras vinculadas.',
            )
          else
            ...computadoras.map((computadora) {
              final conectada = estados[computadora.id] ?? false;
              final ventana = ventanasActivas[computadora.id];

              return Card(
                margin: const EdgeInsets.only(bottom: 12),
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: ListTile(
                    leading: const Icon(
                      Icons.desktop_windows,
                      color: verdeClaro,
                      size: 36,
                    ),
                    title: Text(
                      computadora.nombre,
                      style: const TextStyle(fontWeight: FontWeight.bold),
                    ),
                    subtitle: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const SizedBox(height: 5),
                        Text(
                          conectada ? 'Conectada' : 'Desconectada',
                          style: TextStyle(
                            color: conectada ? verdeClaro : Colors.redAccent,
                          ),
                        ),
                        if (conectada) ...[
                          const SizedBox(height: 5),
                          Text(
                            ventana == null
                                ? 'Esperando actividad...'
                                : 'Programa: ${ventana.nombre}',
                            style: const TextStyle(color: textoSecundario),
                          ),
                          if (ventana != null)
                            Text(
                              ventana.titulo,
                              maxLines: 2,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                color: textoSecundario,
                              ),
                            ),
                        ],
                      ],
                    ),
                    trailing: Icon(
                      Icons.circle,
                      color: conectada ? verdeClaro : Colors.redAccent,
                      size: 13,
                    ),
                  ),
                ),
              );
            }),
        ],
      ),
    );
  }

  Widget pantallaAjustes() {
    return ListView(
      padding: const EdgeInsets.all(20),
      children: [
        const Text(
          'Ajustes',
          style: TextStyle(fontSize: 25, fontWeight: FontWeight.bold),
        ),
        const SizedBox(height: 6),
        const Text(
          'Información y opciones de la aplicación',
          style: TextStyle(color: textoSecundario),
        ),
        const SizedBox(height: 25),
        Card(
          child: ListTile(
            leading: const Icon(Icons.qr_code_scanner, color: verdeClaro),
            title: const Text('Vincular computadora'),
            subtitle: const Text('Escanear el código QR de un equipo'),
            trailing: const Icon(Icons.chevron_right),
            onTap: agregarComputadora,
          ),
        ),
        Card(
          child: ListTile(
            leading: const Icon(Icons.info_outline, color: verdeClaro),
            title: const Text('Acerca de ControlPC'),
            subtitle: const Text('Aplicación de administración de equipos'),
          ),
        ),
        const SizedBox(height: 30),
        Center(
          child: Column(
            children: [
              Image.asset(
                'assets/controlpc_logo.png',
                width: 85,
                height: 85,
                errorBuilder: (context, error, stackTrace) =>
                    const Icon(Icons.desktop_windows, size: 65, color: verdeClaro),
              ),
              const SizedBox(height: 12),
              const Text(
                'ControlPC',
                style: TextStyle(
                  fontSize: 20,
                  fontWeight: FontWeight.bold,
                ),
              ),
              const Text(
                'Aplicación móvil',
                style: TextStyle(color: textoSecundario),
              ),
              const SizedBox(height: 5),
              const Text(
                'Versión 1.0.0',
                style: TextStyle(color: textoSecundario),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget tarjetaResumen(
    String titulo,
    String cantidad,
    IconData icono,
    Color color,
  ) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(18),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icono, color: color, size: 28),
            const SizedBox(height: 12),
            Text(
              cantidad,
              style: TextStyle(
                fontSize: 29,
                fontWeight: FontWeight.bold,
                color: color,
              ),
            ),
            Text(
              titulo,
              style: const TextStyle(color: textoSecundario),
            ),
          ],
        ),
      ),
    );
  }

  Widget tarjetaMensaje(IconData icono, String mensaje) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(25),
        child: Column(
          children: [
            Icon(icono, size: 45, color: textoSecundario),
            const SizedBox(height: 12),
            Text(
              mensaje,
              textAlign: TextAlign.center,
              style: const TextStyle(color: textoSecundario),
            ),
          ],
        ),
      ),
    );
  }

  @override
  void dispose() {
    temporizadorVentanas?.cancel();
    super.dispose();
  }
}

class AgregarComputadora extends StatelessWidget {
  const AgregarComputadora({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Agregar computadora')),
      body: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            const Icon(
              Icons.qr_code_scanner,
              size: 100,
              color: verdeClaro,
            ),
            const SizedBox(height: 25),
            const Text(
              'Vincular una computadora',
              style: TextStyle(fontSize: 23, fontWeight: FontWeight.bold),
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 15),
            const Text(
              'Para agregar un equipo, necesitás escanear el código QR '
              'que muestra ControlPC en esa computadora.',
              textAlign: TextAlign.center,
              style: TextStyle(fontSize: 16, color: textoSecundario),
            ),
            const SizedBox(height: 30),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                style: ElevatedButton.styleFrom(
                  backgroundColor: verde,
                  foregroundColor: Colors.white,
                  padding: const EdgeInsets.all(15),
                ),
                onPressed: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (context) => const EscanerQR(),
                    ),
                  );
                },
               icon: const Icon(Icons.add),
label: const Text('Agregar computadora'),
              ),
            ),
          ],
        ),
      ),
    );
  }
}


class EscanerQR extends StatefulWidget {
  const EscanerQR({super.key});

  @override
  State<EscanerQR> createState() => _EscanerQRState();
}

class _EscanerQRState extends State<EscanerQR> {
  final TextEditingController codigoController = TextEditingController();

  bool cargando = false;

  Future<void> vincularComputadora() async {
    final valor = codigoController.text.trim();

    if (valor.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Ingresá un código de prueba.'),
        ),
      );
      return;
    }

    setState(() {
      cargando = true;
    });

    try {
      await Emparejamiento().vincular(valor);

      if (!mounted) return;

      showDialog(
        context: context,
        builder: (dialogContext) => AlertDialog(
          title: const Text('¡Computadora agregada!'),
          content: const Text(
            'La computadora de demostración se agregó correctamente.',
          ),
          actions: [
            TextButton(
              onPressed: () {
                Navigator.pop(dialogContext);
                Navigator.pop(context);
              },
              child: const Text('Aceptar'),
            ),
          ],
        ),
      );
    } catch (error) {
      if (!mounted) return;

      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text(error.toString())),
      );
    } finally {
      if (mounted) {
        setState(() {
          cargando = false;
        });
      }
    }
  }

  @override
  void dispose() {
    codigoController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Agregar computadora'),
      ),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Icon(
                Icons.desktop_windows,
                size: 90,
                color: verdeClaro,
              ),
              const SizedBox(height: 24),
              const Text(
                'Vinculación de demostración',
                style: TextStyle(
                  fontSize: 22,
                  fontWeight: FontWeight.bold,
                ),
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 12),
              const Text(
                'Ingresá cualquier código de prueba para agregar una computadora ficticia.',
                textAlign: TextAlign.center,
              ),
              const SizedBox(height: 25),
              TextField(
                controller: codigoController,
                decoration: const InputDecoration(
                  labelText: 'Código de prueba',
                  hintText: 'Ejemplo: PC-BIBLIOTECA-06',
                  border: OutlineInputBorder(),
                  prefixIcon: Icon(Icons.qr_code),
                ),
              ),
              const SizedBox(height: 20),
              SizedBox(
                width: double.infinity,
                child: ElevatedButton.icon(
                  style: ElevatedButton.styleFrom(
                    backgroundColor: verde,
                    foregroundColor: Colors.white,
                    padding: const EdgeInsets.all(16),
                  ),
                  onPressed: cargando ? null : vincularComputadora,
                  icon: const Icon(Icons.add),
                  label: Text(
                    cargando ? 'Agregando...' : 'Agregar computadora',
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
