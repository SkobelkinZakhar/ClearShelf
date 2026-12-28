export const languages=["auto","ru","en","de","es","fr"]
const table=new Map(`Программы|Apps|Programme|Programas|Applications
Игры|Games|Spiele|Juegos|Jeux
Компоненты|Components|Komponenten|Componentes|Composants
Очистка|Cleanup|Bereinigung|Limpieza|Nettoyage
История|History|Verlauf|Historial|Historique
Настройки|Settings|Einstellungen|Ajustes|Paramètres
Резервные копии|Backups|Sicherungen|Copias|Sauvegardes
Место на диске|Disk usage|Speicherplatz|Espacio en disco|Espace disque
Состояние|Health|Status|Estado|État
Анализ|Analysis|Analyse|Análisis|Analyse
Доступные|Available|Verfügbar|Disponibles|Disponibles
Недоступно|Unavailable|Nicht verfügbar|No disponible|Indisponible
Все|All|Alle|Todos|Tous
Недавние|Recent|Neu|Recientes|Récentes
Крупные|Large|Groß|Grandes|Volumineuses
Название|Name|Name|Nombre|Nom
Версия|Version|Version|Versión|Version
Размер|Size|Größe|Tamaño|Taille
Установка|Installed|Installiert|Instalación|Installation
Действие|Action|Aktion|Acción|Action
Название или издатель|Name or publisher|Name oder Herausgeber|Nombre o editor|Nom ou éditeur
В браузере|Open in browser|Im Browser|En navegador|Navigateur
Обновить|Refresh|Aktualisieren|Actualizar|Actualiser
Удалить|Uninstall|Entfernen|Desinstalar|Désinstaller
Удалить выбранные|Uninstall selected|Auswahl entfernen|Desinstalar selección|Désinstaller la sélection
Очистить|Clean up|Bereinigen|Limpiar|Nettoyer
Отмена|Cancel|Abbrechen|Cancelar|Annuler
Закрыть|Close|Schließen|Cerrar|Fermer
Пропустить|Skip|Überspringen|Omitir|Passer
Сохранить|Save|Speichern|Guardar|Enregistrer
Быстрая|Quick|Schnell|Rápida|Rapide
Полная|Full|Vollständig|Completa|Complète
Остатки программ|Leftovers|Programmreste|Restos|Résidus
Этот сеанс|This session|Diese Sitzung|Esta sesión|Cette session
Журнал|Log|Protokoll|Registro|Journal
Только просмотр|Read only|Nur lesen|Solo lectura|Lecture seule
Этот компьютер|This PC|Dieser PC|Este equipo|Ce PC
Выбрать все|Select all|Alle auswählen|Seleccionar todo|Tout sélectionner
Папка или файл|Folder or file|Ordner oder Datei|Carpeta o archivo|Dossier ou fichier
Файлы|Files|Dateien|Archivos|Fichiers
Доля в папке|Share|Anteil|Proporción|Part
По системе|System|System|Sistema|Système
Светлая|Light|Hell|Claro|Clair
Тёмная|Dark|Dunkel|Oscuro|Sombre
Настройте ClearShelf|Set up ClearShelf|ClearShelf einrichten|Configurar ClearShelf|Configurer ClearShelf
Разрешить запуск с сайта|Allow launch from website|Start per Website erlauben|Permitir inicio desde la web|Autoriser le lancement depuis le site
Создать ярлык на рабочем столе|Create desktop shortcut|Desktopverknüpfung erstellen|Crear acceso directo|Créer un raccourci sur le bureau
Сворачивать в трей|Minimize to tray|In den Infobereich minimieren|Minimizar a la bandeja|Réduire dans la zone de notification
Запуск с сайта, ярлык и трей|Website, shortcut and tray|Website, Verknüpfung und Infobereich|Web, acceso directo y bandeja|Site, raccourci et zone de notification
Подключите компьютер|Connect your PC|PC verbinden|Conecta tu PC|Connecter votre PC
Запустить в трее|Start in tray|Im Infobereich starten|Iniciar en bandeja|Lancer en arrière-plan
Скачать EXE без установки|Download portable EXE|Portable EXE laden|Descargar EXE portátil|Télécharger l’EXE portable
Проверить|Check|Prüfen|Comprobar|Vérifier
Подключить|Connect|Verbinden|Conectar|Connecter
Отключить|Disconnect|Trennen|Desconectar|Déconnecter
Установленные приложения без системных компонентов|Installed apps excluding system components|Installierte Apps ohne Systemkomponenten|Aplicaciones sin componentes del sistema|Applications hors composants système
Язык|Language|Sprache|Idioma|Langue
Автоматически|Automatic|Automatisch|Automático|Automatique`.split("\n").map(row=>{const [key,...values]=row.split("|");return [key,values]}))
export function language(choice:string, locale=navigator.language){
 const code=choice==="auto"?locale.toLowerCase().split("-")[0]:choice
 return languages.slice(1).includes(code)?code:"en"
}
let index=-1
export function selectLanguage(choice:string){
 const code=language(choice)
 document.documentElement.lang=code
 index=languages.indexOf(code)-2
}
export function t(s:string){return table.get(s)?.[index]??s}
