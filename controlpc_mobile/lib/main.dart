
import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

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

class Inicio extends StatelessWidget {
  const Inicio({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('ControlPC'),
        centerTitle: true,
      ),
      body: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Mis computadoras',
              style: TextStyle(
                fontSize: 24,
                fontWeight: FontWeight.bold,
              ),
            ),
            const SizedBox(height: 20),
            Card(
              child: ListTile(
                leading: const Icon(
                  Icons.computer,
                  size: 40,
                  color: Colors.blue,
                ),
                title: const Text('Equipo de ejemplo'),
                subtitle: const Text('Desconectado'),
                trailing: const Icon(
                  Icons.circle,
                  color: Colors.red,
                  size: 14,
                ),
              ),
            ),
            const SizedBox(height: 20),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton.icon(
                onPressed: () {
                  Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (context) => const AgregarComputadora(),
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

class AgregarComputadora extends StatelessWidget {
  const AgregarComputadora({super.key});

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Agregar computadora'),
      ),
      body: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            const Icon(
              Icons.qr_code_scanner,
              size: 100,
              color: Colors.blue,
            ),
            const SizedBox(height: 25),
            const Text(
              'Vincular una computadora',
              style: TextStyle(
                fontSize: 23,
                fontWeight: FontWeight.bold,
              ),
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
                    MaterialPageRoute(
                      builder: (context) => const EscanerQR(),
                    ),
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

  void detectarCodigo(BarcodeCapture captura) {
    if (codigoDetectado) return;

    final codigos = captura.barcodes;

    if (codigos.isEmpty) return;

    final valor = codigos.first.rawValue;

    if (valor == null || valor.isEmpty) return;

    codigoDetectado = true;

    showDialog(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Código QR detectado'),
        content: SelectableText(valor),
        actions: [
          TextButton(
            onPressed: () {
              Navigator.pop(context);
              Navigator.pop(context);
            },
            child: const Text('Aceptar'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Escanear código QR'),
      ),
      body: Stack(
        children: [
          MobileScanner(
            onDetect: detectarCodigo,
          ),
          Center(
            child: Container(
              width: 250,
              height: 250,
              decoration: BoxDecoration(
                border: Border.all(
                  color: Colors.blue,
                  width: 4,
                ),
                borderRadius: BorderRadius.circular(20),
              ),
            ),
          ),
          const Positioned(
            bottom: 40,
            left: 20,
            right: 20,
            child: Text(
              'Apuntá la cámara hacia el código QR de la computadora',
              textAlign: TextAlign.center,
              style: TextStyle(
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
  