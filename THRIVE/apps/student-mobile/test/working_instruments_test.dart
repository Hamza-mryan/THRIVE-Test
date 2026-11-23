import 'dart:convert';
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:thrive_student/core/network/thrive_api.dart';
import 'package:thrive_student/design_system/thrive_theme.dart';
import 'package:thrive_student/features/history/history_screen.dart';
import 'package:thrive_student/features/screening/data/screening_repository.dart';
import 'package:thrive_student/features/screening/application/screening_controller.dart';
import 'package:thrive_student/features/screening/presentation/screening_screens.dart';
import 'package:thrive_student/l10n/app_localizations.dart';

http.Response response(Object? body, {int status = 200}) => http.Response(
  jsonEncode(body),
  status,
  headers: {'content-type': 'application/json; charset=utf-8'},
);

Map<String, Object?> workingForm({String version = 'working-1'}) => {
  'code': 'HADS',
  'titleAr': 'مقياس القلق والاكتئاب HADS',
  'titleEn': 'Hospital Anxiety and Depression Scale (HADS)',
  'version': version,
  'isDemo': false,
  'isWorkingDraft': true,
  'isClinicalApproved': false,
  'permissionsStatus': 'Unverified',
  'descriptionAr': 'استبيان عمل للقلق والاكتئاب.',
  'descriptionEn': 'A working questionnaire for anxiety and depression.',
  'instructionsAr': 'أجب عن الأسبوع الماضي.',
  'instructionsEn': 'Answer about the past week.',
  'items': [
    {
      'code': 'HADS-01',
      'promptAr': 'سؤال اصطناعي للاختبار',
      'promptEn': 'Synthetic test question',
      'options': [
        {'value': 3, 'labelAr': 'الخيار الأول', 'labelEn': 'First option'},
        {'value': 0, 'labelAr': 'الخيار الثاني', 'labelEn': 'Second option'},
      ],
    },
  ],
};

Map<String, Object?> workingResult() => {
  'sessionId': 'test-session',
  'instrumentCode': 'HADS',
  'state': 'WorkingDraft',
  'rawScore': null,
  'maxScore': null,
  'ruleVersion': 'working-1',
  'reasonAr': 'نتائج خام فقط؛ لا تفسير سريري.',
  'reasonEn': 'Raw results only; no clinical interpretation.',
  'createdAtUtc': '2026-11-22T10:00:00Z',
  'isDemo': false,
  'isWorkingDraft': true,
  'components': [
    {
      'code': 'HADS-A',
      'labelAr': 'القلق HADS-A',
      'labelEn': 'Anxiety HADS-A',
      'rawScore': 5,
      'maxScore': 21,
    },
    {
      'code': 'HADS-D',
      'labelAr': 'الاكتئاب HADS-D',
      'labelEn': 'Depression HADS-D',
      'rawScore': 9,
      'maxScore': 21,
    },
  ],
};

Map<String, Object?> savedSession({String version = 'working-1'}) => {
  'id': 'test-session',
  'instrumentCode': 'HADS',
  'instrumentVersion': version,
  'status': 'InProgress',
  'startedAtUtc': '2026-11-22T10:00:00Z',
  'answers': <Object>[],
  'result': null,
};

Widget localized(Widget child, String locale, {double scale = 1}) =>
    MaterialApp(
      theme: thriveTheme(),
      locale: Locale(locale),
      localizationsDelegates: AppLocalizations.localizationsDelegates,
      supportedLocales: AppLocalizations.supportedLocales,
      builder: (context, content) => MediaQuery(
        data: MediaQuery.of(context).copyWith(
          textScaler: TextScaler.linear(scale),
          disableAnimations: true,
        ),
        child: content!,
      ),
      home: Scaffold(body: child),
    );

void main() {
  registerTransportAndVersionTests();
  registerCanonicalJourneyTests();
  test('HADS accepts null total and keeps independent server components', () {
    final result = ScreeningResult.fromJson(workingResult());
    expect(result.rawScore, isNull);
    expect(result.maxScore, isNull);
    expect(result.instrumentCode, 'HADS');
    expect(result.state, 'WorkingDraft');
    expect(result.isWorkingDraft, isTrue);
    expect(result.components.map((component) => component.code), [
      'HADS-A',
      'HADS-D',
    ]);
    expect(result.components.map((component) => component.rawScore), [5, 9]);
  });

  for (final locale in ['ar', 'en']) {
    testWidgets(
      'working card shows purpose and recall instructions in $locale',
      (tester) async {
        final api = ThriveApi(
          baseUrl: Uri.parse('http://localhost:5280'),
          client: MockClient((_) async => response([workingForm()])),
        );
        addTearDown(api.close);
        await tester.pumpWidget(
          localized(
            ScreeningScreen(repository: ScreeningRepository(api)),
            locale,
          ),
        );
        await tester.pumpAndSettle();
        expect(
          find.text(
            workingForm()[locale == 'ar' ? 'descriptionAr' : 'descriptionEn']!
                as String,
          ),
          findsOneWidget,
        );
        expect(
          find.text(
            workingForm()[locale == 'ar' ? 'instructionsAr' : 'instructionsEn']!
                as String,
          ),
          findsOneWidget,
        );
        final l = await AppLocalizations.delegate.load(Locale(locale));
        expect(find.text(l.workingFormNotice), findsWidgets);
        expect(find.text(l.demoCheckNotice), findsNothing);
      },
    );
  }

  testWidgets(
    'history never resumes an unavailable version using the current form',
    (tester) async {
      final paths = <String>[];
      final api = ThriveApi(
        baseUrl: Uri.parse('http://localhost:5280'),
        client: MockClient((request) async {
          paths.add(request.url.path);
          final body = switch (request.url.path) {
            '/api/v1/me/screenings' => [savedSession(version: 'old-version')],
            '/api/v1/instruments' => [workingForm()],
            '/api/v1/screening/sessions/test-session' => savedSession(
              version: 'old-version',
            ),
            _ => null,
          };
          return response(body, status: body == null ? 404 : 200);
        }),
      );
      addTearDown(api.close);
      await tester.pumpWidget(
        localized(HistoryScreen(repository: ScreeningRepository(api)), 'en'),
      );
      await tester.pumpAndSettle();
      await tester.ensureVisible(find.text('Resume session'));
      await tester.tap(find.text('Resume session'));
      await tester.pumpAndSettle();
      expect(paths, contains('/api/v1/instruments/HADS/versions/old-version'));
      expect(find.byType(QuestionnaireScreen), findsNothing);
      expect(
        find.text(
          'We could not open this saved form version. Refresh your history and try again. Your saved answers have not changed.',
        ),
        findsOneWidget,
      );
    },
  );
}

List<Instrument> canonicalForms() {
  final catalog = jsonDecode(
    File(
      '../../services/backend/src/Thrive.Application/Screening/WorkingInstrumentForms.json',
    ).readAsStringSync(),
  ) as Map<String, dynamic>;
  return (catalog['forms'] as List)
      .map((form) => Instrument.fromJson(form as Map<String, dynamic>))
      .toList();
}

Map<String, Object?> sessionFor(
  Instrument instrument,
  Map<String, int> answers,
) => {
  'id': 'test-session',
  'instrumentCode': instrument.code,
  'instrumentVersion': instrument.version,
  'status': 'InProgress',
  'startedAtUtc': '2026-11-22T10:00:00Z',
  'answers': [
    for (final answer in answers.entries)
      {'itemCode': answer.key, 'value': answer.value},
  ],
  'result': null,
};

Map<String, Object?> resultFor(Instrument instrument) =>
    instrument.code == 'HADS'
    ? {...workingResult(), 'ruleVersion': instrument.version}
    : {
        ...workingResult(),
        'instrumentCode': 'PSS-10',
        'ruleVersion': instrument.version,
        'rawScore': 31,
        'maxScore': 40,
        'components': [
          {
            'code': 'PSS-10',
            'labelAr': 'الضغط المُدرَك PSS-10',
            'labelEn': 'Perceived stress PSS-10',
            'rawScore': 31,
            'maxScore': 40,
          },
        ],
      };

void registerTransportAndVersionTests() {
  test('legacy demo payload keeps its integer total without new metadata', () {
    final legacy = workingResult()
      ..remove('components')
      ..remove('isWorkingDraft')
      ..remove('instrumentCode')
      ..remove('state');
    legacy['rawScore'] = 3;
    legacy['maxScore'] = 6;
    legacy['isDemo'] = true;
    final result = ScreeningResult.fromJson(legacy);
    expect(result.rawScore, 3);
    expect(result.maxScore, 6);
    expect(result.isWorkingDraft, isFalse);
    expect(result.components, isEmpty);
  });

  test(
    'start sends only the instrument identity and expected version',
    () async {
      final bodies = <Object?>[];
      final api = ThriveApi(
        baseUrl: Uri.parse('http://localhost:5280'),
        client: MockClient((request) async {
          bodies.add(jsonDecode(request.body));
          return response(savedSession());
        }),
      );
      addTearDown(api.close);
      final repository = ScreeningRepository(api);
      final session = await repository.start('HADS', version: 'working-1');
      expect(session.instrumentVersion, 'working-1');
      expect(bodies.single, {
        'instrumentCode': 'HADS',
        'instrumentVersion': 'working-1',
      });
      await repository.start('HADS');
      expect(bodies.last, {'instrumentCode': 'HADS'});
    },
  );

  test('start rejects a response from a different version', () async {
    final api = ThriveApi(
      baseUrl: Uri.parse('http://localhost:5280'),
      client: MockClient(
        (_) async => response(savedSession(version: 'different-version')),
      ),
    );
    addTearDown(api.close);
    await expectLater(
      ScreeningRepository(api).start('HADS', version: 'working-1'),
      throwsA(isA<InstrumentVersionUnavailable>()),
    );
  });

  test('controller rejects a session paired with a different form version', () {
    final api = ThriveApi(baseUrl: Uri.parse('http://localhost:5280'));
    addTearDown(api.close);
    expect(
      () => ScreeningController(
        repository: ScreeningRepository(api),
        instrument: Instrument.fromJson(workingForm()),
        session: ScreeningSession.fromJson(
          savedSession(version: 'old-version'),
        ),
      ),
      throwsA(isA<InstrumentVersionUnavailable>()),
    );
  });

  test(
    'canonical source preserves14/10 items and all supplied option order',
    () {
      final forms = canonicalForms();
      final catalog = jsonDecode(
        File(
          '../../services/backend/src/Thrive.Application/Screening/WorkingInstrumentForms.json',
        ).readAsStringSync(),
      ) as Map<String, dynamic>;
      expect(forms.map((form) => form.items.length), [14, 10]);
      expect(
        forms.map(
          (form) => form.items.fold<int>(
            0,
            (total, item) => total + item.options.length,
          ),
        ),
        [56, 50],
      );
      for (var formIndex = 0; formIndex < forms.length; formIndex++) {
        final original =
            (catalog['forms'] as List)[formIndex] as Map<String, dynamic>;
        final items = original['items'] as List;
        for (var index = 0; index < items.length; index++) {
          final source = items[index] as Map<String, dynamic>;
          final actual = forms[formIndex].items[index];
          expect(actual.code, source['code']);
          expect(actual.promptAr, source['promptAr']);
          expect(actual.promptEn, source['promptEn']);
          final options = source['options'] as List;
          expect(
            actual.options.map((option) => option.value),
            options.map((option) => option['value']),
          );
          expect(
            actual.options.map((option) => option.labelAr),
            options.map((option) => option['labelAr']),
          );
          expect(
            actual.options.map((option) => option.labelEn),
            options.map((option) => option['labelEn']),
          );
        }
      }
    },
  );

  testWidgets(
    'history resumes the supported exact old version and its saved answers',
    (tester) async {
      final old = workingForm(version: 'old-version');
      final oldItems = old['items'] as List;
      (oldItems.first as Map<String, Object?>)['promptEn'] =
          'Pinned older question';
      final previous = savedSession(version: 'old-version');
      previous['answers'] = [
        {'itemCode': 'HADS-01', 'value': 3},
      ];
      final api = ThriveApi(
        baseUrl: Uri.parse('http://localhost:5280'),
        client: MockClient(
          (request) async => response(switch (request.url.path) {
            '/api/v1/me/screenings' => [previous],
            '/api/v1/screening/sessions/test-session' => previous,
            '/api/v1/instruments' => [workingForm()],
            '/api/v1/instruments/HADS/versions/old-version' => old,
            _ => throw StateError('Unexpected request'),
          }),
        ),
      );
      addTearDown(api.close);
      await tester.pumpWidget(
        localized(HistoryScreen(repository: ScreeningRepository(api)), 'en'),
      );
      await tester.pumpAndSettle();
      await tester.ensureVisible(find.text('Resume session'));
      await tester.tap(find.text('Resume session'));
      await tester.pumpAndSettle();
      expect(find.text('Pinned older question'), findsOneWidget);
      final group = tester.widget<RadioGroup<int>>(
        find.byType(RadioGroup<int>),
      );
      expect(group.groupValue, 3);
      expect(tester.takeException(), isNull);
    },
  );
}

void registerCanonicalJourneyTests() {
  for (final locale in ['ar', 'en']) {
    for (final configuration in [
      (size: const Size(320, 700), scale: 2.0),
      (size: const Size(700, 320), scale: 1.0),
    ]) {
      testWidgets(
        'all working cards precede demo and reflow in $locale at ${configuration.size} x${configuration.scale}',
        (tester) async {
          await tester.binding.setSurfaceSize(configuration.size);
          addTearDown(() => tester.binding.setSurfaceSize(null));
          final catalog = jsonDecode(
            File(
              '../../services/backend/src/Thrive.Application/Screening/WorkingInstrumentForms.json',
            ).readAsStringSync(),
          ) as Map<String, dynamic>;
          final demo = {
            ...workingForm(),
            'code': 'DEMO-CHECK',
            'titleAr': 'جولة تجربة الاستخدام',
            'titleEn': 'Application usability demo',
            'isWorkingDraft': false,
            'isDemo': true,
            'descriptionAr': '',
            'descriptionEn': '',
            'instructionsAr': '',
            'instructionsEn': '',
          };
          final api = ThriveApi(
            baseUrl: Uri.parse('http://localhost:5280'),
            client: MockClient(
              (_) async => response([demo, ...catalog['forms'] as List]),
            ),
          );
          addTearDown(api.close);
          final l = await AppLocalizations.delegate.load(Locale(locale));
          await tester.pumpWidget(
            localized(
              ScreeningScreen(repository: ScreeningRepository(api)),
              locale,
              scale: configuration.scale,
            ),
          );
          await tester.pumpAndSettle();
          final forms = canonicalForms();
          final titles = [
            for (final form in forms)
              locale == 'ar' ? form.titleAr : form.titleEn,
          ];
          final demoTitle =
              demo[locale == 'ar' ? 'titleAr' : 'titleEn']! as String;
          expect(
            tester.getTopLeft(find.text(titles[0])).dy,
            lessThan(tester.getTopLeft(find.text(titles[1])).dy),
          );
          expect(
            tester.getTopLeft(find.text(titles[1])).dy,
            lessThan(tester.getTopLeft(find.text(demoTitle)).dy),
          );
          for (final form in forms) {
            expect(
              find.text(
                locale == 'ar' ? form.descriptionAr : form.descriptionEn,
              ),
              findsOneWidget,
            );
            expect(
              find.text(
                locale == 'ar' ? form.instructionsAr : form.instructionsEn,
              ),
              findsOneWidget,
            );
            expect(
              find.text(l.instrumentQuestionCount(form.items.length)),
              findsOneWidget,
            );
          }
          expect(find.text(l.workingFormNotice), findsNWidgets(2));
          await tester.ensureVisible(find.text(demoTitle));
          expect(tester.takeException(), isNull);
        },
      );
    }
    for (final instrument in canonicalForms()) {
      testWidgets(
        '${instrument.code} pauses and resumes confirmed answers in $locale',
        (tester) async {
          await tester.binding.setSurfaceSize(const Size(800, 1100));
          addTearDown(() => tester.binding.setSurfaceSize(null));
          final answers = {
            for (final item in instrument.items.take(2))
              item.code: item.options.first.value,
          };
          final saved = sessionFor(instrument, answers);
          final catalog = jsonDecode(
            File(
              '../../services/backend/src/Thrive.Application/Screening/WorkingInstrumentForms.json',
            ).readAsStringSync(),
          ) as Map<String, dynamic>;
          final api = ThriveApi(
            baseUrl: Uri.parse('http://localhost:5280'),
            client: MockClient((request) async {
              expect(request.method, 'GET');
              return response(switch (request.url.path) {
                '/api/v1/me/screenings' => [saved],
                '/api/v1/screening/sessions/test-session' => saved,
                '/api/v1/instruments' => catalog['forms'],
                _ => throw StateError('Unexpected request'),
              });
            }),
          );
          addTearDown(api.close);
          final l = await AppLocalizations.delegate.load(Locale(locale));
          await tester.pumpWidget(
            localized(
              HistoryScreen(repository: ScreeningRepository(api)),
              locale,
            ),
          );
          await tester.pumpAndSettle();
          await tester.ensureVisible(find.text(l.resumeCheck));
          await tester.tap(find.text(l.resumeCheck));
          await tester.pumpAndSettle();
          expect(
            find.text(
              locale == 'ar'
                  ? instrument.items[2].promptAr
                  : instrument.items[2].promptEn,
            ),
            findsOneWidget,
          );
          await tester.ensureVisible(find.text(l.previous));
          await tester.tap(find.text(l.previous));
          await tester.pumpAndSettle();
          expect(
            find.text(
              locale == 'ar'
                  ? instrument.items[1].promptAr
                  : instrument.items[1].promptEn,
            ),
            findsOneWidget,
          );
          final group = tester.widget<RadioGroup<int>>(
            find.byType(RadioGroup<int>),
          );
          expect(group.groupValue, instrument.items[1].options.first.value);
          await tester.ensureVisible(find.text(l.pauseCheck));
          await tester.tap(find.text(l.pauseCheck));
          await tester.pumpAndSettle();
          expect(find.byType(QuestionnaireScreen), findsNothing);
          expect(find.text(l.resumeCheck), findsOneWidget);
          expect(answers.length, 2);
          expect(tester.takeException(), isNull);
        },
      );
      testWidgets(
        '${instrument.code} completes every source item in $locale with server-only results',
        (tester) async {
          await tester.binding.setSurfaceSize(const Size(800, 1100));
          addTearDown(() => tester.binding.setSurfaceSize(null));
          final answers = <String, int>{};
          final requests = <String>[];
          final api = ThriveApi(
            baseUrl: Uri.parse('http://localhost:5280'),
            client: MockClient((request) async {
              requests.add('${request.method} ${request.url.path}');
              if (request.method == 'PUT') {
                final itemCode = request.url.pathSegments.last;
                final body = jsonDecode(request.body) as Map<String, dynamic>;
                expect(body.keys, ['value']);
                answers[itemCode] = body['value'] as int;
                return response(sessionFor(instrument, answers));
              }
              expect(request.method, 'POST');
              expect(
                request.url.path,
                '/api/v1/screening/sessions/test-session/submit',
              );
              expect(request.body, isEmpty);
              return response(resultFor(instrument));
            }),
          );
          addTearDown(api.close);
          final l = await AppLocalizations.delegate.load(Locale(locale));
          await tester.pumpWidget(
            localized(
              QuestionnaireScreen(
                repository: ScreeningRepository(api),
                instrument: instrument,
                session: ScreeningSession.fromJson(sessionFor(instrument, {})),
              ),
              locale,
            ),
          );
          await tester.pumpAndSettle();
          for (var index = 0; index < instrument.items.length; index++) {
            final item = instrument.items[index];
            expect(
              find.text(locale == 'ar' ? item.promptAr : item.promptEn),
              findsOneWidget,
            );
            final options = tester
                .widgetList<RadioListTile<int>>(find.byType(RadioListTile<int>))
                .toList();
            expect(
              options.map((option) => option.value),
              item.options.map((option) => option.value),
            );
            await tester.ensureVisible(find.byType(RadioListTile<int>).first);
            await tester.tap(find.byType(RadioListTile<int>).first);
            await tester.pumpAndSettle();
            expect(answers[item.code], item.options.first.value);
            final button = find.text(
              index + 1 == instrument.items.length ? l.submitCheck : l.next,
            );
            await tester.ensureVisible(button);
            await tester.tap(button);
            await tester.pumpAndSettle();
          }
          expect(answers.length, instrument.items.length);
          expect(requests.length, instrument.items.length + 1);
          expect(find.byType(ResultContent), findsOneWidget);
          final expected = ScreeningResult.fromJson(resultFor(instrument));
          for (final component in expected.components) {
            expect(
              find.text(locale == 'ar' ? component.labelAr : component.labelEn),
              findsOneWidget,
            );
            expect(
              find.text(
                l.rawScoreValue(component.rawScore, component.maxScore),
              ),
              findsOneWidget,
            );
          }
          expect(find.text(l.workingFormNotice), findsOneWidget);
          expect(find.text(l.rawResultNotice), findsOneWidget);
          expect(find.byKey(const Key('urgent-help')), findsOneWidget);
          expect(tester.takeException(), isNull);
        },
      );

      for (final configuration in [
        (size: const Size(320, 700), scale: 2.0),
        (size: const Size(700, 320), scale: 1.0),
      ]) {
        testWidgets(
          '${instrument.code} question and results reflow in $locale at ${configuration.size} x${configuration.scale}',
          (tester) async {
            await tester.binding.setSurfaceSize(configuration.size);
            addTearDown(() => tester.binding.setSurfaceSize(null));
            final api = ThriveApi(baseUrl: Uri.parse('http://localhost:5280'));
            addTearDown(api.close);
            await tester.pumpWidget(
              localized(
                QuestionnaireScreen(
                  repository: ScreeningRepository(api),
                  instrument: instrument,
                  session: ScreeningSession.fromJson(
                    sessionFor(instrument, {}),
                  ),
                ),
                locale,
                scale: configuration.scale,
              ),
            );
            await tester.pumpAndSettle();
            expect(find.byKey(const Key('urgent-help')), findsOneWidget);
            await tester.ensureVisible(find.byType(RadioListTile<int>).last);
            expect(tester.takeException(), isNull);
            await tester.pumpWidget(
              localized(
                ResultContent(
                  result: ScreeningResult.fromJson(resultFor(instrument)),
                ),
                locale,
                scale: configuration.scale,
              ),
            );
            await tester.pumpAndSettle();
            for (final component in ScreeningResult.fromJson(
              resultFor(instrument),
            ).components) {
              await tester.ensureVisible(
                find.text(
                  locale == 'ar' ? component.labelAr : component.labelEn,
                ),
              );
            }
            expect(tester.takeException(), isNull);
          },
        );
      }
    }
  }
}
