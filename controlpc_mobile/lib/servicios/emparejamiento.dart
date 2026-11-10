import 'dart:convert';
import 'dart:io';

import 'package:crypto/crypto.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/io_client.dart';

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
      nombre: json['nombre'] ?? '',
      titulo: json['titulo'] ?? '',
      pid: json['pid'] ?? 0,
      hora: json['hora'] ?? '',
    );
  }
}

class Emparejamiento {
  final almacenamiento = const FlutterSecureStorage();

  String calcularHuella(List<int> certificado) {
    return sha256.convert(certificado).toString().toUpperCase();
  }

  HttpClient crearCliente(Uri servidor, String huellaEsperada) {
  final cliente = HttpClient();

  cliente.badCertificateCallback = (certificado, host, port) {
    final huella = calcularHuella(certificado.der);

    final coincideHost = host == servidor.host;
    final coincidePuerto = port == servidor.port;
    final coincideHuella = huella == huellaEsperada;
    print('CONTROLPC TLS - Huella recibida: $huella');
print('CONTROLPC TLS - Huella guardada: $huellaEsperada');

    print('CONTROLPC TLS - Host correcto: $coincideHost');
    print('CONTROLPC TLS - Puerto correcto: $coincidePuerto');
    print('CONTROLPC TLS - Huella correcta: $coincideHuella');

    return coincideHost && coincidePuerto && coincideHuella;
  };

  return cliente;
}

  Future<void> vincular(String contenidoQR) async {
    final datos = jsonDecode(contenidoQR);
    

    if (datos is! Map<String, dynamic>) {
      throw Exception('El QR no tiene un formato valido.');
    }

    final direccion = datos['direccion'];
    final codigo = datos['codigo'];
    final huella = datos['huella'];

    if (direccion is! String ||
        codigo is! String ||
        huella is! String ||
        direccion.isEmpty ||
        codigo.isEmpty ||
        huella.isEmpty) {
      throw Exception('Faltan datos en el codigo QR.');
    }

    final huellaNormalizada = huella.toUpperCase();

    if (!RegExp(r'^[A-F0-9]{64}$').hasMatch(huellaNormalizada)) {
      throw Exception('La huella del certificado no es valida.');
    }

    final servidor = Uri.parse(direccion);

    if (servidor.scheme != 'https' ||
        servidor.port != 5055 ||
        servidor.host.isEmpty) {
      throw Exception('La direccion de la computadora no es valida.');
    }

    final clienteHttp = crearCliente(servidor, huellaNormalizada);
    final cliente = IOClient(clienteHttp);

    try {
      final respuesta = await cliente.post(
        servidor.resolve('/api/emparejamiento/autorizar'),
        headers: {
          'X-ControlPC-Codigo': codigo,
          'X-ControlPC-Dispositivo': 'ControlPC Mobile',
        },
      ).timeout(const Duration(seconds: 10));

      if (respuesta.statusCode != 200) {
        throw Exception(
          'No se pudo vincular la computadora. '
          'Codigo HTTP: ${respuesta.statusCode}',
        );
      }

      final resultado = jsonDecode(respuesta.body);

      if (resultado is! Map<String, dynamic>) {
        throw Exception('Respuesta invalida del agente.');
      }

      final token = resultado['token'];
      final id = resultado['id'];

      if (token is! String || id == null || token.isEmpty) {
        throw Exception('El agente no devolvio las credenciales.');
      }

      await almacenamiento.write(key: 'token_$id', value: token);
      await almacenamiento.write(key: 'direccion_$id', value: direccion);
      await almacenamiento.write(key: 'nombre_$id', value: 'Computadora $id');
      await almacenamiento.write(
        key: 'huella_$id',
        value: huellaNormalizada,
      );
    } finally {
      cliente.close();
    }
  }

  Future<List<ComputadoraVinculada>> obtenerComputadoras() async {
    final datos = await almacenamiento.readAll();
    final computadoras = <ComputadoraVinculada>[];

    for (final entrada in datos.entries) {
      if (!entrada.key.startsWith('token_')) continue;

      final id = entrada.key.substring(6);

      final direccion = datos['direccion_$id'];
      final nombre = datos['nombre_$id'];
      final huella = datos['huella_$id'];

      if (direccion == null || huella == null) continue;

      computadoras.add(
        ComputadoraVinculada(
          id: id,
          nombre: nombre ?? 'Computadora',
          direccion: direccion,
          token: entrada.value,
          huella: huella,
        ),
      );
    }

    return computadoras;
  }

  Future<bool> estaConectada(ComputadoraVinculada computadora) async {
  final servidor = Uri.parse(computadora.direccion);
  final clienteHttp = crearCliente(servidor, computadora.huella);
  final cliente = IOClient(clienteHttp);

  try {
    final respuesta = await cliente
        .get(
          servidor.resolve('/api/status'),
          headers: {'X-ControlPC-Token': computadora.token},
        )
        .timeout(const Duration(seconds: 5));

    print('CONTROLPC - HTTP: ${respuesta.statusCode}');
    print('CONTROLPC - RESPUESTA: ${respuesta.body}');

    return respuesta.statusCode == 200;
  } catch (error) {
    print('CONTROLPC - ERROR: $error');
    return false;
  } finally {
    cliente.close();
  }
}

  Future<VentanaActiva?> obtenerVentanaActiva(
    ComputadoraVinculada computadora,
  ) async {
    final servidor = Uri.parse(computadora.direccion);
    final clienteHttp = crearCliente(servidor, computadora.huella);
    final cliente = IOClient(clienteHttp);

    try {
      final respuesta = await cliente
          .get(
            servidor.resolve('/api/ventana-activa'),
            headers: {
              'X-ControlPC-Token': computadora.token,
            },
          )
          .timeout(const Duration(seconds: 5));

      if (respuesta.statusCode != 200) {
        return null;
      }

      if (respuesta.body == 'null' || respuesta.body.isEmpty) {
        return null;
      }

      final datos = jsonDecode(respuesta.body);

      if (datos is! Map<String, dynamic>) {
        return null;
      }

      return VentanaActiva.fromJson(datos);
    } catch (_) {
      return null;
    } finally {
      cliente.close();
    }
  }
}