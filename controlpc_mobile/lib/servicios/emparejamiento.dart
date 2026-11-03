import 'dart:convert';
import 'dart:io';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/io_client.dart';

class ComputadoraVinculada {
  final String id;
  final String nombre;
  final String direccion;
  final String token;

  ComputadoraVinculada({
    required this.id,
    required this.nombre,
    required this.direccion,
    required this.token,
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

  static const String huellaCertificado =
      'B10C8928142848F1DAC3769439702BB22E1BE941';

  String convertirHex(List<int> bytes) {
    return bytes
        .map((byte) => byte.toRadixString(16).padLeft(2, '0'))
        .join()
        .toUpperCase();
  }

  HttpClient crearCliente(Uri servidor) {
    final cliente = HttpClient();

    cliente.badCertificateCallback = (certificado, host, port) {
      final huella = convertirHex(certificado.sha1);

      return host == servidor.host &&
          port == servidor.port &&
          huella == huellaCertificado;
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

    if (direccion is! String ||
        codigo is! String ||
        direccion.isEmpty ||
        codigo.isEmpty) {
      throw Exception('Faltan datos en el codigo QR.');
    }

    final servidor = Uri.parse(direccion);

    if (servidor.scheme != 'https' ||
        servidor.port != 5055 ||
        servidor.host.isEmpty) {
      throw Exception('La direccion de la computadora no es valida.');
    }

    final clienteHttp = crearCliente(servidor);
    final cliente = IOClient(clienteHttp);

    try {
      final respuesta = await cliente.post(
        servidor.resolve('/api/emparejamiento/autorizar'),
        headers: {
          'X-ControlPC-Codigo': codigo,
          'X-ControlPC-Dispositivo': 'ControlPC Mobile',
        },
      );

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

      if (direccion == null) continue;

      computadoras.add(
        ComputadoraVinculada(
          id: id,
          nombre: nombre ?? 'Computadora',
          direccion: direccion,
          token: entrada.value,
        ),
      );
    }

    return computadoras;
  }

   Future<bool> estaConectada(ComputadoraVinculada computadora) async {
    final servidor = Uri.parse(computadora.direccion);
    final clienteHttp = crearCliente(servidor);
    final cliente = IOClient(clienteHttp);

    try {
      final respuesta = await cliente
          .get(
            servidor.resolve('/api/status'),
            headers: {'X-ControlPC-Token': computadora.token},
          )
          .timeout(const Duration(seconds: 5));

      return respuesta.statusCode == 200;
    } catch (_) {
      return false;
    } finally {
      cliente.close();
    }
  }

  Future<VentanaActiva?> obtenerVentanaActiva(
      ComputadoraVinculada computadora) async {
    final servidor = Uri.parse(computadora.direccion);
    final clienteHttp = crearCliente(servidor);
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