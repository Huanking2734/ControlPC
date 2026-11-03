
import 'dart:convert';
import 'dart:io';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/io_client.dart';

class Emparejamiento {
  final almacenamiento = const FlutterSecureStorage();

  // Huella digital del certificado HTTPS de ControlPC.
  static const String huellaCertificado =
      'B10C8928142848F1DAC3769439702BB22E1BE941';

      String convertirHex(List<int> bytes) {
  return bytes
      .map((byte) => byte.toRadixString(16).padLeft(2, '0'))
      .join()
      .toUpperCase();
}

  Future<void> vincular(String contenidoQR) async {
    // Leer los datos del QR.
    final datos = jsonDecode(contenidoQR);

    if (datos is! Map<String, dynamic>) {
      throw Exception('El QR no tiene un formato valido.');
    }

    final direccion = datos['direccion'];
    final codigo = datos['codigo'];

    if (direccion is! String || codigo is! String ||
        direccion.isEmpty || codigo.isEmpty) {
      throw Exception('Faltan datos en el codigo QR.');
    }

    final servidor = Uri.parse(direccion);

    if (servidor.scheme != 'https' ||
        servidor.port != 5055 ||
        servidor.host.isEmpty) {
      throw Exception('La direccion de la computadora no es valida.');
    }

    // Crear una conexión HTTPS que verifica la huella del certificado.
    final clienteHttp = HttpClient();

    clienteHttp.badCertificateCallback =
        (certificado, host, port) {
      final huella = convertirHex(certificado.sha1);

      return host == servidor.host &&
          port == servidor.port &&
          huella == huellaCertificado;
    };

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

      // Guardar las credenciales de forma segura en el celular.
      await almacenamiento.write(
        key: 'token_$id',
        value: token,
      );

      await almacenamiento.write(
        key: 'direccion_$id',
        value: direccion,
      );

      await almacenamiento.write(
        key: 'nombre_$id',
        value: 'ControlPC Mobile',
      );
    } finally {
      cliente.close();
    }
  }
}
