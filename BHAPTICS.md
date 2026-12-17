# Подключение bHaptics

1. На ПК капсулы запусти bHaptics Player и подключи к нему жилет.
2. Скопируй `bhaptics-settings.example.json` рядом с EXE и назови копию `bhaptics-settings.json`.
3. Впиши App ID в `workspaceId` и API Key в `sdkApiKey`. Оба значения берутся из приложения в [bHaptics Developer Portal](https://developer.bhaptics.com/applications).
4. Запусти игру и проверь эффект при выстреле. Для нативных эффектов отключи Audio-to-Haptics в Player. Значение `intensity` задаёт интенсивность от 0 до 100.

Храни рабочий файл с ключом на ПК капсулы. [Условия использования SDK](bHaptics-LICENSE.txt).
