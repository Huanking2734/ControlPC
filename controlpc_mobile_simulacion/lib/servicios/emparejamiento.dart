
class ComputadoraVinculada {
  final String id;
  final String nombre;
  final String direccion;
  final String token;
  final String huella;

  ComputadoraVinculada({
    required this.id,
    required this.nombre,
    required this.direccion,
    required this.token,
    required this.huella,
  });
}

class VentanaActiva {
  final String nombre;
  final String titulo;
  final int pid;
  final String hora;

  VentanaActiva({
    required this.nombre,
    required this.titulo,
    required this.pid,
    required this.hora,
  });

  factory VentanaActiva.fromJson(Map<String, dynamic> json) {
    return VentanaActiva(
      nombre: json['nombre']?.toString() ?? '',
      titulo: json['titulo']?.toString() ?? '',
      pid: int.tryParse(json['pid'].toString()) ?? 0,
      hora: json['hora']?.toString() ?? '',
    );
  }
}

class Emparejamiento {
  // Lista compartida por todas las instancias del servicio.
  static final List<ComputadoraVinculada> _computadoras = [
    ComputadoraVinculada(
      id: 'demo-1',
      nombre: 'Biblioteca - Equipo 01',
      direccion: 'SIMULACION',
      token: 'demo-token-1',
      huella: 'demo-huella-1',
    ),
    ComputadoraVinculada(
      id: 'demo-2',
      nombre: 'Biblioteca - Equipo 02',
      direccion: 'SIMULACION',
      token: 'demo-token-2',
      huella: 'demo-huella-2',
    ),
    ComputadoraVinculada(
      id: 'demo-3',
      nombre: 'Biblioteca - Equipo 03',
      direccion: 'SIMULACION',
      token: 'demo-token-3',
      huella: 'demo-huella-3',
    ),
    ComputadoraVinculada(
      id: 'demo-4',
      nombre: 'Biblioteca - Equipo 04',
      direccion: 'SIMULACION',
      token: 'demo-token-4',
      huella: 'demo-huella-4',
    ),
    ComputadoraVinculada(
      id: 'demo-5',
      nombre: 'Biblioteca - Equipo 05',
      direccion: 'SIMULACION',
      token: 'demo-token-5',
      huella: 'demo-huella-5',
    ),
  ];

  static final Map<String, bool> _estados = {
    'demo-1': true,
    'demo-2': true,
    'demo-3': true,
    'demo-4': false,
    'demo-5': false,
  };

  static final Map<String, VentanaActiva> _ventanas = {
    'demo-1': VentanaActiva(
      nombre: 'Google Chrome',
      titulo: 'Google - Biblioteca',
      pid: 1200,
      hora: '12:10',
    ),
    'demo-2': VentanaActiva(
      nombre: 'Microsoft Word',
      titulo: 'Documento1 - Word',
      pid: 1450,
      hora: '12:12',
    ),
    'demo-3': VentanaActiva(
      nombre: 'Explorador de archivos',
      titulo: 'Documentos',
      pid: 1680,
      hora: '12:15',
    ),
  };

  static int _contador = 6;

  Future<List<ComputadoraVinculada>> obtenerComputadoras() async {
    return List<ComputadoraVinculada>.from(_computadoras);
  }

  Future<bool> estaConectada(
    ComputadoraVinculada computadora,
  ) async {
    return _estados[computadora.id] ?? false;
  }

  Future<VentanaActiva?> obtenerVentanaActiva(
    ComputadoraVinculada computadora,
  ) async {
    if (!(_estados[computadora.id] ?? false)) {
      return null;
    }

    return _ventanas[computadora.id];
  }

  Future<void> vincular(String contenidoQR) async {
    if (contenidoQR.trim().isEmpty) {
      throw Exception('El código de demostración está vacío.');
    }

    final numero = _contador;
    final id = 'demo-$numero';

    final computadora = ComputadoraVinculada(
      id: id,
      nombre: 'Biblioteca - Equipo ${numero.toString().padLeft(2, '0')}',
      direccion: 'SIMULACION',
      token: 'demo-token-$numero',
      huella: 'demo-huella-$numero',
    );

    _computadoras.add(computadora);
    _estados[id] = true;

    _ventanas[id] = VentanaActiva(
      nombre: 'Escritorio de Windows',
      titulo: 'Equipo de demostración $numero',
      pid: 2000 + numero,
      hora: '12:20',
    );

    _contador++;
  }
}
