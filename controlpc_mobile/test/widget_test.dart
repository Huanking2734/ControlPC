import 'package:flutter_test/flutter_test.dart';
import 'package:controlpc_mobile/main.dart';

void main() {
  testWidgets('ControlPC inicia correctamente', (WidgetTester tester) async {
    await tester.pumpWidget(const ControlPC());

    expect(find.text('Mis computadoras'), findsOneWidget);
    expect(find.text('Agregar computadora'), findsOneWidget);
  });
}