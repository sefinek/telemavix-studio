#ifndef AppVersion
  #error Compile through Telemavix.Build, which passes AppVersion, FileVersion, Architecture, SourceDir, RepoRoot, OutputDir and OutputName.
#endif

#define AppGuid "285212C3-78F8-4A92-AE19-52D33596D266"
#define AppName "Telemavix Studio"
#define AppMutexName "Global\OsmoOverlay-" + AppGuid
#define AppExeName "Telemavix.exe"
#define ProjectExt ".ovproj"
#define ProjectProgId "OsmoOverlay.Project"

// The ready page's summary is built in UpdateReadyMemo below, which adds the previous version to the dependencies' list.
#define Dependency_NoUpdateReadyMemo
#include "dependencies\CodeDependencies.iss"

[Setup]
AppId={{{#AppGuid}}
AppMutex={#AppMutexName}
AppName={#AppName}
AppVersion={#AppVersion}
VersionInfoVersion={#FileVersion}
VersionInfoDescription={#AppName} Setup
AppPublisher=Sefinek
AppPublisherURL=https://sefinek.net
AppSupportURL=https://github.com/sefinek/telemavix-studio/issues
AppUpdatesURL=https://github.com/sefinek/telemavix-studio/releases
AppCopyright=Copyright (C) 2026 Sefinek
AppContact=contact@sefinek.net
DefaultDirName={autopf}\{#AppName}
OutputDir={#OutputDir}
OutputBaseFilename={#OutputName}
LicenseFile={#RepoRoot}\LICENSE
ArchitecturesAllowed={#Architecture}
ArchitecturesInstallIn64BitMode={#Architecture}
SetupArchitecture=x64
PrivilegesRequired=lowest
DisableDirPage=no
DirExistsWarning=no
DisableProgramGroupPage=yes
AlwaysShowDirOnReadyPage=yes
CloseApplications=yes
ChangesAssociations=yes
Compression=lzma2/max
SolidCompression=yes
WizardStyle=classic dark

SetupIconFile={#RepoRoot}\Telemavix.Gui\Assets\Telemavix.ico
UninstallDisplayIcon={app}\{#AppExeName}
UninstallDisplayName={#AppName}

#call EmitLanguagesSection

[CustomMessages]
english.CreateStartMenuIcon=Create a &Start Menu shortcut
arabic.CreateStartMenuIcon=إنشاء اختصار في قائمة &ابدأ
armenian.CreateStartMenuIcon=Ստեղծել &Մեկնարկ ընտրացանկի դյուրանցում
brazilianportuguese.CreateStartMenuIcon=Criar um atalho no menu &Iniciar
bulgarian.CreateStartMenuIcon=Създаване на пряк път в менюто &Старт
catalan.CreateStartMenuIcon=Crea una drecera al menú &Inici
chinesesimplified.CreateStartMenuIcon=创建开始菜单快捷方式(&S)
chinesetraditional.CreateStartMenuIcon=建立開始功能表捷徑(&S)
corsican.CreateStartMenuIcon=Creà un culligamentu in u &menu Start
czech.CreateStartMenuIcon=Vytvořit zástupce v nabídce &Start
danish.CreateStartMenuIcon=Opret en genvej i &Startmenuen
dutch.CreateStartMenuIcon=Snelkoppeling aanmaken in het &Startmenu
finnish.CreateStartMenuIcon=Luo pikakuvake &Käynnistä-valikkoon
french.CreateStartMenuIcon=Créer un raccourci dans le menu &Démarrer
german.CreateStartMenuIcon=Verknüpfung im &Startmenü erstellen
hebrew.CreateStartMenuIcon=צור קיצור דרך ב&תפריט התחלה
hungarian.CreateStartMenuIcon=Parancsikon létrehozása a &Start menüben
italian.CreateStartMenuIcon=Crea un collegamento nel menu &Start
japanese.CreateStartMenuIcon=スタートメニューにショートカットを作成する(&S)
korean.CreateStartMenuIcon=시작 메뉴에 바로 가기 만들기(&S)
lithuanian.CreateStartMenuIcon=Sukurti nuorodą meniu &Pradėti
norwegian.CreateStartMenuIcon=Opprett snarvei i &Start-menyen
polish.CreateStartMenuIcon=Utwórz skrót w &menu Start
portuguese.CreateStartMenuIcon=Criar um atalho no menu &Iniciar
russian.CreateStartMenuIcon=Создать ярлык в меню &Пуск
slovak.CreateStartMenuIcon=Vytvoriť skratku v ponuke &Štart
slovenian.CreateStartMenuIcon=Ustvari bližnjico v meniju &Start
spanish.CreateStartMenuIcon=Crear un acceso directo en el menú &Inicio
swedish.CreateStartMenuIcon=Skapa en genväg i &Start-menyn
tamil.CreateStartMenuIcon=தொடக்க மெனுவில் குறுக்குவழி உருவாக்கு(&S)
thai.CreateStartMenuIcon=สร้างทางลัดใน&เมนูเริ่ม
turkish.CreateStartMenuIcon=&Başlat menüsüne kısayol oluştur
ukrainian.CreateStartMenuIcon=Створити ярлик у меню &Пуск

english.RemovingPreviousVersion=Removing the previous version...
arabic.RemovingPreviousVersion=جارٍ إزالة الإصدار السابق...
armenian.RemovingPreviousVersion=Նախորդ տարբերակի հեռացում...
brazilianportuguese.RemovingPreviousVersion=Removendo a versão anterior...
bulgarian.RemovingPreviousVersion=Премахване на предишната версия...
catalan.RemovingPreviousVersion=S'està eliminant la versió anterior...
chinesesimplified.RemovingPreviousVersion=正在删除旧版本...
chinesetraditional.RemovingPreviousVersion=正在移除舊版本...
corsican.RemovingPreviousVersion=Rimozione di a versione precedente...
czech.RemovingPreviousVersion=Odstraňování předchozí verze...
danish.RemovingPreviousVersion=Fjerner den tidligere version...
dutch.RemovingPreviousVersion=Vorige versie verwijderen...
finnish.RemovingPreviousVersion=Poistetaan edellistä versiota...
french.RemovingPreviousVersion=Suppression de la version précédente...
german.RemovingPreviousVersion=Vorherige Version wird entfernt...
hebrew.RemovingPreviousVersion=מסיר את הגרסה הקודמת...
hungarian.RemovingPreviousVersion=Az előző verzió eltávolítása...
italian.RemovingPreviousVersion=Rimozione della versione precedente...
japanese.RemovingPreviousVersion=以前のバージョンを削除しています...
korean.RemovingPreviousVersion=이전 버전을 제거하는 중...
lithuanian.RemovingPreviousVersion=Šalinama ankstesnė versija...
norwegian.RemovingPreviousVersion=Fjerner den forrige versjonen...
polish.RemovingPreviousVersion=Usuwanie poprzedniej wersji...
portuguese.RemovingPreviousVersion=A remover a versão anterior...
russian.RemovingPreviousVersion=Удаление предыдущей версии...
slovak.RemovingPreviousVersion=Odstraňovanie predchádzajúcej verzie...
slovenian.RemovingPreviousVersion=Odstranjevanje prejšnje različice...
spanish.RemovingPreviousVersion=Eliminando la versión anterior...
swedish.RemovingPreviousVersion=Tar bort den tidigare versionen...
tamil.RemovingPreviousVersion=முந்தைய பதிப்பை அகற்றுகிறது...
thai.RemovingPreviousVersion=กำลังลบเวอร์ชันก่อนหน้า...
turkish.RemovingPreviousVersion=Önceki sürüm kaldırılıyor...
ukrainian.RemovingPreviousVersion=Видалення попередньої версії...

AppRunningOnUninstall=Telemavix Studio is currently running.%n%nWould you like to close it?
arabic.AppRunningOnUninstall=Telemavix Studio قيد التشغيل حاليًا.%n%nهل تريد إغلاقه؟
armenian.AppRunningOnUninstall=Telemavix Studio-ն այժմ աշխատում է։%n%nՑանկանո՞ւմ եք փակել այն։
brazilianportuguese.AppRunningOnUninstall=O Telemavix Studio está em execução.%n%nDeseja fechá-lo?
bulgarian.AppRunningOnUninstall=Telemavix Studio в момента работи.%n%nЖелаете ли да го затворите?
catalan.AppRunningOnUninstall=El Telemavix Studio s'està executant.%n%nVoleu tancar-lo?
chinesesimplified.AppRunningOnUninstall=Telemavix Studio 当前正在运行。%n%n是否要关闭它？
chinesetraditional.AppRunningOnUninstall=Telemavix Studio 目前正在執行。%n%n是否要將其關閉？
corsican.AppRunningOnUninstall=Telemavix Studio hè in esecuzione.%n%nVulete chjudelu?
czech.AppRunningOnUninstall=Telemavix Studio je právě spuštěno.%n%nChcete jej ukončit?
danish.AppRunningOnUninstall=Telemavix Studio kører i øjeblikket.%n%nVil du lukke det?
dutch.AppRunningOnUninstall=Telemavix Studio wordt momenteel uitgevoerd.%n%nWilt u het sluiten?
finnish.AppRunningOnUninstall=Telemavix Studio on parhaillaan käynnissä.%n%nHaluatko sulkea sen?
french.AppRunningOnUninstall=Telemavix Studio est actuellement en cours d'exécution.%n%nSouhaitez-vous le fermer ?
german.AppRunningOnUninstall=Telemavix Studio wird derzeit ausgeführt.%n%nMöchten Sie es schließen?
hebrew.AppRunningOnUninstall=Telemavix Studio פועל כעת.%n%nהאם ברצונך לסגור אותו?
hungarian.AppRunningOnUninstall=A Telemavix Studio jelenleg fut.%n%nSzeretné bezárni?
italian.AppRunningOnUninstall=Telemavix Studio è attualmente in esecuzione.%n%nSi desidera chiuderlo?
japanese.AppRunningOnUninstall=Telemavix Studio は現在実行中です。%n%n終了しますか？
korean.AppRunningOnUninstall=Telemavix Studio가 현재 실행 중입니다.%n%n종료하시겠습니까?
lithuanian.AppRunningOnUninstall=Telemavix Studio šiuo metu veikia.%n%nAr norite ją uždaryti?
norwegian.AppRunningOnUninstall=Telemavix Studio kjører for øyeblikket.%n%nVil du lukke det?
polish.AppRunningOnUninstall=Telemavix Studio jest obecnie uruchomiony.%n%nCzy chcesz go zamknąć?
portuguese.AppRunningOnUninstall=O Telemavix Studio está em execução.%n%nPretende fechá-lo?
russian.AppRunningOnUninstall=Telemavix Studio в данный момент запущен.%n%nХотите закрыть его?
slovak.AppRunningOnUninstall=Telemavix Studio je momentálne spustené.%n%nChcete ho ukončiť?
slovenian.AppRunningOnUninstall=Telemavix Studio se trenutno izvaja.%n%nAli ga želite zapreti?
spanish.AppRunningOnUninstall=Telemavix Studio se está ejecutando actualmente.%n%n¿Desea cerrarlo?
swedish.AppRunningOnUninstall=Telemavix Studio körs för närvarande.%n%nVill du stänga det?
tamil.AppRunningOnUninstall=Telemavix Studio தற்போது இயங்கிக்கொண்டிருக்கிறது.%n%nஅதை மூட விரும்புகிறீர்களா?
thai.AppRunningOnUninstall=Telemavix Studio กำลังทำงานอยู่%n%nคุณต้องการปิดโปรแกรมหรือไม่?
turkish.AppRunningOnUninstall=Telemavix Studio şu anda çalışıyor.%n%nKapatmak ister misiniz?
ukrainian.AppRunningOnUninstall=Telemavix Studio наразі запущено.%n%nБажаєте закрити його?

AppCloseFailed=Telemavix Studio couldn't be closed. Please close it manually and try again.
arabic.AppCloseFailed=تعذر إغلاق Telemavix Studio. يرجى إغلاقه يدويًا والمحاولة مرة أخرى.
armenian.AppCloseFailed=Չհաջողվեց փակել Telemavix Studio-ն։ Խնդրում ենք փակել այն ձեռքով և կրկին փորձել։
brazilianportuguese.AppCloseFailed=Não foi possível fechar o Telemavix Studio. Feche-o manualmente e tente novamente.
bulgarian.AppCloseFailed=Telemavix Studio не можа да бъде затворен. Моля, затворете го ръчно и опитайте отново.
catalan.AppCloseFailed=No s'ha pogut tancar el Telemavix Studio. Tanqueu-lo manualment i torneu-ho a provar.
chinesesimplified.AppCloseFailed=无法关闭 Telemavix Studio。请手动关闭它，然后重试。
chinesetraditional.AppCloseFailed=無法關閉 Telemavix Studio。請手動關閉它，然後再試一次。
corsican.AppCloseFailed=Ùn hè statu pussibule di chjode Telemavix Studio. Chjuditelu manualmente è pruvate torna.
czech.AppCloseFailed=Telemavix Studio se nepodařilo ukončit. Ukončete jej ručně a zkuste to znovu.
danish.AppCloseFailed=Telemavix Studio kunne ikke lukkes. Luk det manuelt, og prøv igen.
dutch.AppCloseFailed=Telemavix Studio kon niet worden gesloten. Sluit het handmatig en probeer het opnieuw.
finnish.AppCloseFailed=Telemavix Studiota ei voitu sulkea. Sulje se manuaalisesti ja yritä uudelleen.
french.AppCloseFailed=Impossible de fermer Telemavix Studio. Veuillez le fermer manuellement et réessayer.
german.AppCloseFailed=Telemavix Studio konnte nicht geschlossen werden. Bitte schließen Sie es manuell und versuchen Sie es erneut.
hebrew.AppCloseFailed=לא ניתן היה לסגור את Telemavix Studio. יש לסגור אותו באופן ידני ולנסות שוב.
hungarian.AppCloseFailed=Nem sikerült bezárni a Telemavix Studio alkalmazást. Zárja be kézzel, majd próbálkozzon újra.
italian.AppCloseFailed=Impossibile chiudere Telemavix Studio. Chiuderlo manualmente e riprovare.
japanese.AppCloseFailed=Telemavix Studio を終了できませんでした。手動で終了してから、もう一度お試しください。
korean.AppCloseFailed=Telemavix Studio를 종료할 수 없습니다. 수동으로 종료한 후 다시 시도해 주세요.
lithuanian.AppCloseFailed=Nepavyko uždaryti Telemavix Studio. Uždarykite ją rankiniu būdu ir bandykite dar kartą.
norwegian.AppCloseFailed=Telemavix Studio kunne ikke lukkes. Lukk det manuelt og prøv igjen.
polish.AppCloseFailed=Nie udało się zamknąć Telemavix Studio. Zamknij go ręcznie i spróbuj ponownie.
portuguese.AppCloseFailed=Não foi possível fechar o Telemavix Studio. Feche-o manualmente e tente novamente.
russian.AppCloseFailed=Не удалось закрыть Telemavix Studio. Закройте его вручную и повторите попытку.
slovak.AppCloseFailed=Telemavix Studio sa nepodarilo ukončiť. Ukončite ho ručne a skúste to znova.
slovenian.AppCloseFailed=Programa Telemavix Studio ni bilo mogoče zapreti. Zaprite ga ročno in poskusite znova.
spanish.AppCloseFailed=No se pudo cerrar Telemavix Studio. Ciérrelo manualmente e inténtelo de nuevo.
swedish.AppCloseFailed=Det gick inte att stänga Telemavix Studio. Stäng det manuellt och försök igen.
tamil.AppCloseFailed=Telemavix Studio-வை மூட முடியவில்லை. அதை கைமுறையாக மூடிவிட்டு மீண்டும் முயற்சிக்கவும்.
thai.AppCloseFailed=ไม่สามารถปิด Telemavix Studio ได้ โปรดปิดโปรแกรมด้วยตนเองแล้วลองอีกครั้ง
turkish.AppCloseFailed=Telemavix Studio kapatılamadı. Lütfen uygulamayı elle kapatın ve tekrar deneyin.
ukrainian.AppCloseFailed=Не вдалося закрити Telemavix Studio. Закрийте його вручну та спробуйте ще раз.

PreviousVersionMemo=Old files:%1Files of version %2 will be removed first.%1Settings, presets and projects will be kept.
arabic.PreviousVersionMemo=الملفات القديمة:%1ستتم إزالة ملفات الإصدار %2 أولاً.%1سيتم الاحتفاظ بالإعدادات والإعدادات المسبقة والمشاريع.
armenian.PreviousVersionMemo=Հին ֆայլեր՝%1Նախ կհեռացվեն %2 տարբերակի ֆայլերը։%1Կարգավորումները, նախադրված կարգավորումները և նախագծերը կպահպանվեն։
brazilianportuguese.PreviousVersionMemo=Arquivos antigos:%1Os arquivos da versão %2 serão removidos primeiro.%1As configurações, predefinições e projetos serão preservados.
bulgarian.PreviousVersionMemo=Стари файлове:%1Файловете на версия %2 ще бъдат премахнати първо.%1Настройките, предварителните настройки и проектите ще бъдат запазени.
catalan.PreviousVersionMemo=Fitxers antics:%1Primer s'eliminaran els fitxers de la versió %2.%1Es conservaran la configuració, els ajustos predefinits i els projectes.
chinesesimplified.PreviousVersionMemo=旧文件：%1将首先删除版本 %2 的文件。%1设置、预设和项目将被保留。
chinesetraditional.PreviousVersionMemo=舊檔案：%1將先移除版本 %2 的檔案。%1設定、預設集和專案將會保留。
corsican.PreviousVersionMemo=Vechji fugliali:%1I fugliali di a versione %2 seranu cacciati prima.%1L'impostazioni, e preimpostazioni è i prughjetti seranu cunservati.
czech.PreviousVersionMemo=Staré soubory:%1Nejprve budou odstraněny soubory verze %2.%1Nastavení, předvolby a projekty budou zachovány.
danish.PreviousVersionMemo=Gamle filer:%1Filerne fra version %2 fjernes først.%1Indstillinger, forudindstillinger og projekter bevares.
dutch.PreviousVersionMemo=Oude bestanden:%1De bestanden van versie %2 worden eerst verwijderd.%1Instellingen, voorinstellingen en projecten blijven behouden.
finnish.PreviousVersionMemo=Vanhat tiedostot:%1Version %2 tiedostot poistetaan ensin.%1Asetukset, esiasetukset ja projektit säilytetään.
french.PreviousVersionMemo=Anciens fichiers :%1Les fichiers de la version %2 seront d'abord supprimés.%1Les paramètres, préréglages et projets seront conservés.
german.PreviousVersionMemo=Alte Dateien:%1Die Dateien der Version %2 werden zuerst entfernt.%1Einstellungen, Voreinstellungen und Projekte bleiben erhalten.
hebrew.PreviousVersionMemo=קבצים ישנים:%1הקבצים של גרסה %2 יוסרו תחילה.%1ההגדרות, ההגדרות המוגדרות מראש והפרויקטים יישמרו.
hungarian.PreviousVersionMemo=Régi fájlok:%1Először a(z) %2 verzió fájljai kerülnek eltávolításra.%1A beállítások, az előbeállítások és a projektek megmaradnak.
italian.PreviousVersionMemo=File precedenti:%1I file della versione %2 verranno rimossi per primi.%1Le impostazioni, i preset e i progetti verranno conservati.
japanese.PreviousVersionMemo=古いファイル：%1バージョン %2 のファイルが先に削除されます。%1設定、プリセット、プロジェクトは保持されます。
korean.PreviousVersionMemo=이전 파일:%1버전 %2의 파일이 먼저 제거됩니다.%1설정, 프리셋 및 프로젝트는 유지됩니다.
lithuanian.PreviousVersionMemo=Seni failai:%1Pirmiausia bus pašalinti %2 versijos failai.%1Nustatymai, išankstiniai nustatymai ir projektai bus išsaugoti.
norwegian.PreviousVersionMemo=Gamle filer:%1Filene fra versjon %2 fjernes først.%1Innstillinger, forhåndsinnstillinger og prosjekter beholdes.
polish.PreviousVersionMemo=Stare pliki:%1Pliki wersji %2 zostaną najpierw usunięte.%1Ustawienia, presety i projekty zostaną zachowane.
portuguese.PreviousVersionMemo=Ficheiros antigos:%1Os ficheiros da versão %2 serão removidos primeiro.%1As definições, predefinições e projetos serão preservados.
russian.PreviousVersionMemo=Старые файлы:%1Сначала будут удалены файлы версии %2.%1Настройки, пресеты и проекты будут сохранены.
slovak.PreviousVersionMemo=Staré súbory:%1Najprv budú odstránené súbory verzie %2.%1Nastavenia, predvoľby a projekty zostanú zachované.
slovenian.PreviousVersionMemo=Stare datoteke:%1Najprej bodo odstranjene datoteke različice %2.%1Nastavitve, prednastavitve in projekti bodo ohranjeni.
spanish.PreviousVersionMemo=Archivos antiguos:%1Primero se eliminarán los archivos de la versión %2.%1Se conservarán la configuración, los ajustes preestablecidos y los proyectos.
swedish.PreviousVersionMemo=Gamla filer:%1Filerna från version %2 tas bort först.%1Inställningar, förinställningar och projekt bevaras.
tamil.PreviousVersionMemo=பழைய கோப்புகள்:%1%2 பதிப்பின் கோப்புகள் முதலில் அகற்றப்படும்.%1அமைப்புகள், முன்னமைவுகள் மற்றும் திட்டங்கள் தக்கவைக்கப்படும்.
thai.PreviousVersionMemo=ไฟล์เก่า:%1ไฟล์ของเวอร์ชัน %2 จะถูกลบออกก่อน%1การตั้งค่า ค่าที่ตั้งไว้ล่วงหน้า และโปรเจกต์จะถูกเก็บรักษาไว้
turkish.PreviousVersionMemo=Eski dosyalar:%1Önce %2 sürümünün dosyaları kaldırılacaktır.%1Ayarlar, ön ayarlar ve projeler korunacaktır.
ukrainian.PreviousVersionMemo=Старі файли:%1Спочатку буде видалено файли версії %2.%1Налаштування, пресети та проєкти буде збережено.

[Tasks]
Name: "CreateDesktopIcon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Check: not IsUpdating
Name: "CreateStartMenuIcon"; Description: "{cm:CreateStartMenuIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Check: not IsUpdating
Name: "AssociateProjects"; Description: "{cm:AssocFileExtension,{#AppName},{#ProjectExt}}"; Check: not IsUpdating

[InstallDelete]
; Up to 0.6.x the app was self-contained. A hostfxr.dll left next to Telemavix.exe makes the apphost treat the app as self-contained again and look for the runtime here instead of the installed one. Files that no uninstaller knows (an update to 0.7.0 rewrote its list) can only be removed here; everything the package ships is copied afterwards.
Type: files; Name: "{app}\hostfxr.dll"
Type: files; Name: "{app}\hostpolicy.dll"
Type: files; Name: "{app}\coreclr.dll"
Type: files; Name: "{app}\clrjit.dll"
Type: files; Name: "{app}\mscor*.dll"
Type: files; Name: "{app}\createdump.exe"
Type: files; Name: "{app}\ucrtbase.dll"
Type: files; Name: "{app}\api-ms-win-*.dll"
Type: files; Name: "{app}\System.*.dll"
Type: files; Name: "{app}\Microsoft.Win32.*.dll"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; Desktop
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Check: KeepDesktopShortcut
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: CreateDesktopIcon; Check: not IsUpdating

; Start Menu
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Check: KeepStartMenuShortcut
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: CreateStartMenuIcon; Check: not IsUpdating

[Registry]
; The same keys as the app's Settings > Interface > Project files (ProjectFileAssociation).
Root: HKCU; Subkey: "Software\Classes\{#ProjectExt}"; ValueType: string; ValueData: "{#ProjectProgId}"; Flags: uninsdeletekey; Check: ShouldAssociateProjects
Root: HKCU; Subkey: "Software\Classes\{#ProjectProgId}"; ValueType: string; ValueData: "{#AppName} project"; Flags: uninsdeletekey; Check: ShouldAssociateProjects
Root: HKCU; Subkey: "Software\Classes\{#ProjectProgId}\DefaultIcon"; ValueType: string; ValueData: """{app}\{#AppExeName}"",0"; Check: ShouldAssociateProjects
Root: HKCU; Subkey: "Software\Classes\{#ProjectProgId}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExeName}"" ""%1"""; Check: ShouldAssociateProjects

[Run]
Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent; Check: not IsUpdating
Filename: "{app}\{#AppExeName}"; WorkingDir: "{app}"; Flags: nowait postinstall; Check: IsUpdating

[Code]
var
  // Taken before the previous version's uninstaller runs - it deletes the shortcuts unconditionally.
  HadDesktopShortcut, HadStartMenuShortcut: Boolean;
  // Likewise the file association - the previous version's uninstaller deletes its registry keys.
  HadProjectAssociation: Boolean;

function CmdLineParamExists(const Value: String): Boolean;
var
  i: Integer;
begin
  Result := False;
  for i := 1 to ParamCount do
    if CompareText(ParamStr(i), Value) = 0 then
    begin
      Result := True;
      Exit;
    end;
end;

function IsUpdating(): Boolean;
begin
  Result := CmdLineParamExists('/UPDATE');
end;

// Passed to the previous version's uninstaller by an update (UninstallPreviousVersion): the data it would clear has to survive.
// /KEEPMAPCACHE is the older name, still passed because the uninstallers of earlier versions know only that one.
function KeepsData(): Boolean;
begin
  Result := CmdLineParamExists('/KEEPDATA') or CmdLineParamExists('/KEEPMAPCACHE');
end;

function KeepDesktopShortcut(): Boolean;
begin
  Result := IsUpdating() and HadDesktopShortcut;
end;

function KeepStartMenuShortcut(): Boolean;
begin
  Result := IsUpdating() and HadStartMenuShortcut;
end;

function ShouldAssociateProjects(): Boolean;
begin
  Result := WizardIsTaskSelected('AssociateProjects') or (IsUpdating() and HadProjectAssociation);
end;

function GetUninstallString(): String;
var
  Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';
  Result := '';
  if not RegQueryStringValue(HKCU, Key, 'UninstallString', Result) then
    RegQueryStringValue(HKLM, Key, 'UninstallString', Result);
end;

function InitializeSetup(): Boolean;
var
  Waited: Integer;
begin
  // The app starts the update and exits right away - give it a moment to close before AppMutex is checked.
  Waited := 0;
  while IsUpdating() and CheckForMutexes('{#AppMutexName}') and (Waited < 15000) do
  begin
    Sleep(250);
    Waited := Waited + 250;
  end;

  HadDesktopShortcut := FileExists(ExpandConstant('{autodesktop}\OsmoOverlay.lnk')) or FileExists(ExpandConstant('{autodesktop}\{#AppName}.lnk'));
  HadStartMenuShortcut := FileExists(ExpandConstant('{autoprograms}\OsmoOverlay.lnk')) or FileExists(ExpandConstant('{autoprograms}\{#AppName}.lnk'));
  HadProjectAssociation := RegKeyExists(HKCU, 'Software\Classes\{#ProjectExt}');

#if Architecture == "x64compatible"
  // The x64 build needs the x64 runtime even when it runs on ARM64.
  Dependency_ForceX64 := True;
#endif
  Dependency_AddDotNet100;
  Result := True;
end;

function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if not CheckForMutexes('{#AppMutexName}') then Exit;

  if SuppressibleMsgBox(CustomMessage('AppRunningOnUninstall'), mbConfirmation, MB_YESNO, IDYES) <> IDYES then
  begin
    Result := False;
    Exit;
  end;

  Exec('taskkill.exe', '/f /im {#AppExeName}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if ResultCode <> 0 then
  begin
    SuppressibleMsgBox(CustomMessage('AppCloseFailed'), mbError, MB_OK, IDOK);
    Result := False;
    Exit;
  end;
  Sleep(1500);
end;

// Files left in a folder: the previous version's removal is measured by how many of them have gone.
function CountFiles(const Dir: String): Integer;
var
  FindRec: TFindRec;
begin
  Result := 0;
  if FindFirst(AddBackslash(Dir) + '*', FindRec) then
  try
    repeat
      if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
      begin
        if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
          Result := Result + CountFiles(AddBackslash(Dir) + FindRec.Name)
        else
          Result := Result + 1;
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

// Removes the previous version first, so files it had and this one doesn't (renamed or dropped DLLs) don't stay behind.
// The uninstaller hands its work to a copy of itself in %TEMP% and returns at once, so Exec alone doesn't wait for the
// files to go: its log (unins000.dat) disappearing is the end of it.
procedure UninstallPreviousVersion();
var
  UninstallString, UninstallLog: String;
  ResultCode, Waited: Integer;
  Progress: TOutputProgressWizardPage;
  Total, Left: Integer;
begin
  UninstallString := RemoveQuotes(GetUninstallString());
  if UninstallString = '' then
  begin
    Log('UninstallPreviousVersion: no previous version registered');
    Exit;
  end;

  UninstallLog := ChangeFileExt(UninstallString, '.dat');
  Log(Format('UninstallPreviousVersion: running "%s"', [UninstallString]));

  // The removal runs hidden; the installer shows its progress instead, as the share of the old files already gone.
  Total := CountFiles(ExtractFileDir(UninstallString));
  if Total < 1 then Total := 1;
  Progress := CreateOutputProgressPage(CustomMessage('RemovingPreviousVersion'), '');
  Progress.SetProgress(0, Total);
  Progress.Show;
  try
    if not Exec(UninstallString, '/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /KEEPDATA /KEEPMAPCACHE', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    begin
      Log(Format('UninstallPreviousVersion: failed to start "%s"', [UninstallString]));
      Exit;
    end;
    if ResultCode <> 0 then
      Log(Format('UninstallPreviousVersion: exit code %d', [ResultCode]));

    Waited := 0;
    while FileExists(UninstallLog) and (Waited < 60000) do
    begin
      Left := CountFiles(ExtractFileDir(UninstallString));
      if Left > Total then Left := Total;
      Progress.SetProgress(Total - Left, Total);
      Sleep(200);
      Waited := Waited + 200;
    end;
  finally
    Progress.SetProgress(Total, Total);
    Progress.Hide;
  end;

  if FileExists(UninstallLog) then
    Log('UninstallPreviousVersion: the previous version was still being removed after 60 s')
  else
    Log(Format('UninstallPreviousVersion: removed after %d ms', [Waited]));
end;

// What the program stores for itself and can rebuild (map tiles, summaries, DJI keys, benchmark). Settings, presets, projects and logs stay.
// Removing the program ends its use of the map providers, whose cached tiles go with it - a silent uninstall (winget) included.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if (CurUninstallStep <> usPostUninstall) or KeepsData() then Exit;

  DataDir := AddBackslash(ExpandConstant('{localappdata}\Telemavix'));
  DelTree(DataDir + 'map-tiles', True, True, True);
  DelTree(DataDir + 'cache', True, True, True);
  DelTree(DataDir + 'dji-keychains', True, True, True);
  DelTree(DataDir + 'benchmark', True, True, True);
end;

// The ready page's summary: the usual lines, the dependencies to install and, on top of an existing copy, what happens to it.
function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  Key, Version: String;
begin
  Result := Dependency_UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo, MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo);

  if GetUninstallString() = '' then Exit;

  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';
  if not RegQueryStringValue(HKCU, Key, 'DisplayVersion', Version) then
    if not RegQueryStringValue(HKLM, Key, 'DisplayVersion', Version) then
      Version := '?';

  Result := Result + NewLine + NewLine + FmtMessage(CustomMessage('PreviousVersionMemo'), [NewLine + Space, Version]);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then UninstallPreviousVersion();
end;
