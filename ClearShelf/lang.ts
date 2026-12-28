export const languages=["auto","ru","en","de","es","fr","zh"]
const table=new Map(`Программы|Apps|Programme|Programas|Applications|应用
Игры|Games|Spiele|Juegos|Jeux|游戏
Компоненты|Components|Komponenten|Componentes|Composants|组件
Очистка|Cleanup|Bereinigung|Limpieza|Nettoyage|清理
История|History|Verlauf|Historial|Historique|历史记录
Настройки|Settings|Einstellungen|Ajustes|Paramètres|设置
Резервные копии|Backups|Sicherungen|Copias|Sauvegardes|备份
Место на диске|Disk usage|Speicherplatz|Espacio en disco|Espace disque|磁盘空间
Состояние|Health|Status|Estado|État|状态
Анализ|Analysis|Analyse|Análisis|Analyse|分析
Доступные|Available|Verfügbar|Disponibles|Disponibles|可用
Недоступно|Unavailable|Nicht verfügbar|No disponible|Indisponible|不可用
Все|All|Alle|Todos|Tous|全部
Недавние|Recent|Neu|Recientes|Récentes|最近
Крупные|Large|Groß|Grandes|Volumineuses|大型应用
Название|Name|Name|Nombre|Nom|名称
Версия|Version|Version|Versión|Version|版本
Размер|Size|Größe|Tamaño|Taille|大小
Установка|Installed|Installiert|Instalación|Installation|安装日期
Действие|Action|Aktion|Acción|Action|操作
Название или издатель|Name or publisher|Name oder Herausgeber|Nombre o editor|Nom ou éditeur|名称或发布者
В браузере|Open in browser|Im Browser|En navegador|Navigateur|在浏览器中打开
Обновить|Refresh|Aktualisieren|Actualizar|Actualiser|刷新
Удалить|Uninstall|Entfernen|Desinstalar|Désinstaller|卸载
Удалить выбранные|Uninstall selected|Auswahl entfernen|Desinstalar selección|Désinstaller la sélection|卸载所选
Очистить|Clean up|Bereinigen|Limpiar|Nettoyer|清理
Отмена|Cancel|Abbrechen|Cancelar|Annuler|取消
Закрыть|Close|Schließen|Cerrar|Fermer|关闭
Пропустить|Skip|Überspringen|Omitir|Passer|跳过
Сохранить|Save|Speichern|Guardar|Enregistrer|保存
Быстрая|Quick|Schnell|Rápida|Rapide|快速
Полная|Full|Vollständig|Completa|Complète|全面
Остатки программ|Leftovers|Programmreste|Restos|Résidus|应用残留
Этот сеанс|This session|Diese Sitzung|Esta sesión|Cette session|本次会话
Журнал|Log|Protokoll|Registro|Journal|日志
Только просмотр|Read only|Nur lesen|Solo lectura|Lecture seule|只读
Этот компьютер|This PC|Dieser PC|Este equipo|Ce PC|此电脑
Выбрать все|Select all|Alle auswählen|Seleccionar todo|Tout sélectionner|全选
Папка или файл|Folder or file|Ordner oder Datei|Carpeta o archivo|Dossier ou fichier|文件夹或文件
Файлы|Files|Dateien|Archivos|Fichiers|文件
Доля в папке|Share|Anteil|Proporción|Part|文件夹占比
По системе|System|System|Sistema|Système|跟随系统
Светлая|Light|Hell|Claro|Clair|浅色
Тёмная|Dark|Dunkel|Oscuro|Sombre|深色
Настройте ClearShelf|Set up ClearShelf|ClearShelf einrichten|Configurar ClearShelf|Configurer ClearShelf|设置ClearShelf
Разрешить запуск с сайта|Allow launch from website|Start per Website erlauben|Permitir inicio desde la web|Autoriser le lancement depuis le site|允许从网站启动
Создать ярлык на рабочем столе|Create desktop shortcut|Desktopverknüpfung erstellen|Crear acceso directo|Créer un raccourci sur le bureau|创建桌面快捷方式
Сворачивать в трей|Minimize to tray|In den Infobereich minimieren|Minimizar a la bandeja|Réduire dans la zone de notification|最小化到托盘
Запуск с сайта, ярлык и трей|Website, shortcut and tray|Website, Verknüpfung und Infobereich|Web, acceso directo y bandeja|Site, raccourci et zone de notification|网站启动、快捷方式和托盘
Подключите компьютер|Connect your PC|PC verbinden|Conecta tu PC|Connecter votre PC|连接电脑
Запустить в трее|Start in tray|Im Infobereich starten|Iniciar en bandeja|Lancer en arrière-plan|在托盘中启动
Скачать EXE без установки|Download portable EXE|Portable EXE laden|Descargar EXE portátil|Télécharger l’EXE portable|下载免安装版EXE
Проверить|Check|Prüfen|Comprobar|Vérifier|检查
Подключить|Connect|Verbinden|Conectar|Connecter|连接
Отключить|Disconnect|Trennen|Desconectar|Déconnecter|断开连接
Установленные приложения без системных компонентов|Installed apps excluding system components|Installierte Apps ohne Systemkomponenten|Aplicaciones sin componentes del sistema|Applications hors composants système|已安装应用（不含系统组件）
Язык|Language|Sprache|Idioma|Langue|语言
Автоматически|Automatic|Automatisch|Automático|Automatique|自动
Библиотека|Library|Bibliothek|Biblioteca|Bibliothèque|应用库
Веб-версия|Web app|Web-App|Versión web|Version web|网页版
Демонстрация|Demo|Demo|Demo|Démo|演示
Подключиться снова|Reconnect|Erneut verbinden|Reconectar|Se reconnecter|重新连接
Проверить связь|Check connection|Verbindung prüfen|Comprobar conexión|Tester la connexion|检查连接
Объём папок и файлов|Folder and file sizes|Ordner- und Dateigrößen|Tamaño de carpetas y archivos|Taille des dossiers et fichiers|文件夹和文件大小
О проекте|About|Über das Projekt|Acerca del proyecto|À propos|关于项目
Поддержать проект на GitHub|Star on GitHub|Stern auf GitHub geben|Dar una estrella en GitHub|Mettre une étoile sur GitHub|在 GitHub 上加星
Сообщить об ошибке|Report a bug|Fehler melden|Informar de un error|Signaler un bug|报告问题
Предложить улучшение|Suggest a feature|Verbesserung vorschlagen|Proponer una mejora|Proposer une amélioration|提出建议
Обращения на GitHub видны всем. Логи и данные ПК не прикрепляются.|GitHub issues are public. No logs or PC data are attached.|GitHub-Issues sind öffentlich. Keine Protokolle oder PC-Daten werden angehängt.|Los informes son públicos. No se adjuntan registros ni datos del equipo.|Les tickets sont publics. Aucun journal ni donnée du PC ne sont joints.|GitHub 反馈是公开的。不会附加日志或电脑数据。`.split("\n").map(row=>{const [key,...values]=row.split("|");return [key,values]}))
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
