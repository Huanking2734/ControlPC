import 'dart:async';
import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

import 'servicios/emparejamiento.dart';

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
        scaffoldBackgroundColor: const Color(0xFF101820),
        colorScheme: ColorScheme.fromSeed(
          seedColor: Colors.blue,
          brightness: Brightness.dark,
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
      MaterialPageRoute(builder: (context) => const AgregarComputadora()),
    );

    cargarComputadoras();
  }

  @override
  Widget build(BuildContext context) {
    final conectadas = estados.values.where((estado) => estado).length;

    return Scaffold(
      appBar: AppBar(
        title: const Text('ControlPC'),
        centerTitle: true,
        actions: [
          IconButton(
            onPressed: cargarComputadoras,
            icon: const Icon(Icons.refresh),
            tooltip: 'Actualizar',
          ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: cargarComputadoras,
        child: ListView(
          padding: const EdgeInsets.all(20),
          children: [
            const Text(
              'Panel general',
              style: TextStyle(fontSize: 25, fontWeight: FontWeight.bold),
            ),
            const SizedBox(height: 5),
            const Text(
              'Administración de computadoras',
              style: TextStyle(color: Colors.white60),
            ),
            const SizedBox(height: 20),

            Row(
              children: [
                Expanded(
                  child: Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        children: [
                          Text(
                            '${computadoras.length}',
                            style: const TextStyle(
                              fontSize: 28,
                              fontWeight: FontWeight.bold,
                            ),
                          ),
                          const Text('Registradas'),
                        ],
                      ),
                    ),
                  ),
                ),
                Expanded(
                  child: Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        children: [
                          Text(
                            '$conectadas',
                            style: const TextStyle(
                              fontSize: 28,
                              fontWeight: FontWeight.bold,
                              color: Colors.green,
                            ),
                          ),
                          const Text('Conectadas'),
                        ],
                      ),
                    ),
                  ),
                ),
              ],
            ),

            const SizedBox(height: 25),

            const Text(
              'Mis computadoras',
              style: TextStyle(fontSize: 20, fontWeight: FontWeight.bold),
            ),

            const SizedBox(height: 10),

            if (cargando)
              const Center(
                child: Padding(
                  padding: EdgeInsets.all(25),
                  child: CircularProgressIndicator(),
                ),
              )
            else if (computadoras.isEmpty)
              const Card(
                child: Padding(
                  padding: EdgeInsets.all(25),
                  child: Column(
                    children: [
                      Icon(Icons.computer, size: 50, color: Colors.white54),
                      SizedBox(height: 10),
                      Text('Todavía no hay computadoras vinculadas'),
                    ],
                  ),
                ),
              )
            else
              ...computadoras.map((computadora) {
                final conectada = estados[computadora.id] ?? false;

                return Card(
                  child: ListTile(
                    leading: const Icon(
                      Icons.computer,
                      size: 38,
                      color: Colors.blue,
                    ),
                    title: Text(computadora.nombre),
                    subtitle: Column(
  crossAxisAlignment: CrossAxisAlignment.start,
  children: [
    Text(conectada ? 'Conectada' : 'Desconectada'),
    if (conectada) ...[
      const SizedBox(height: 5),
      Text(
        ventanasActivas[computadora.id] == null
            ? 'Esperando actividad...'
            : 'Programa: ${ventanasActivas[computadora.id]!.nombre}',
        style: const TextStyle(color: Colors.lightBlueAccent),
      ),
      if (ventanasActivas[computadora.id] != null)
        Text(
          ventanasActivas[computadora.id]!.titulo,
          maxLines: 2,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(color: Colors.white60),
        ),
    ],
  ],
),
                    trailing: Icon(
                      Icons.circle,
                      color: conectada ? Colors.green : Colors.red,
                      size: 14,
                    ),
                  ),
                );
              }),

            const SizedBox(height: 20),

            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                onPressed: agregarComputadora,
                icon: const Icon(Icons.add),
                label: const Text('Agregar computadora'),
              ),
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
        padding: const EdgeInsets.all(20),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            const Icon(Icons.qr_code_scanner, size: 100, color: Colors.blue),
            const SizedBox(height: 25),
            const Text(
              'Vincular una computadora',
              style: TextStyle(fontSize: 23, fontWeight: FontWeight.bold),
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 15),
            const Text(
              'Para agregar un equipo, necesitás escanear '
              'el código QR que muestra ControlPC en esa computadora.',
              textAlign: TextAlign.center,
              style: TextStyle(fontSize: 16),
            ),
            const SizedBox(height: 30),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                onPressed: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(builder: (context) => const EscanerQR()),
                  );
                },
                icon: const Icon(Icons.camera_alt),
                label: const Text('Escanear código QR'),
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
  bool codigoDetectado = false;

  String mensaje = 'Apuntá la cámara hacia el código QR de la computadora';

  void detectarCodigo(BarcodeCapture captura) {
    if (codigoDetectado) return;

    final codigos = captura.barcodes;
    if (codigos.isEmpty) return;

    final valor = codigos.first.rawValue;
    if (valor == null || valor.isEmpty) return;

    codigoDetectado = true;

    setState(() {
      mensaje = 'QR detectado. Intentando conectar...';
    });

    vincularComputadora(valor);
  }

  Future<void> vincularComputadora(String valor) async {
    try {
      await Emparejamiento().vincular(valor);

      if (!mounted) return;

      showDialog(
        context: context,
        builder: (dialogContext) => AlertDialog(
          title: const Text('¡Computadora vinculada!'),
          content: const Text('El celular fue autorizado correctamente.'),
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

      showDialog(
        context: context,
        builder: (dialogContext) => AlertDialog(
          title: const Text('Error de vinculacion'),
          content: Text(error.toString()),
          actions: [
            TextButton(
              onPressed: () {
                Navigator.pop(dialogContext);

                setState(() {
                  codigoDetectado = false;
                  mensaje = 'Volvé a escanear el código QR';
                });
              },
              child: const Text('Reintentar'),
            ),
          ],
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Escanear código QR')),
      body: Stack(
        children: [
          MobileScanner(onDetect: detectarCodigo),
          Center(
            child: Container(
              width: 250,
              height: 250,
              decoration: BoxDecoration(
                border: Border.all(color: Colors.blue, width: 4),
                borderRadius: BorderRadius.circular(20),
              ),
            ),
          ),
          Positioned(
            bottom: 40,
            left: 20,
            right: 20,
            child: Text(
              mensaje,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontSize: 16,
                backgroundColor: Colors.black54,
              ),
            ),
          ),
        ],
      ),
    );
  }
}
