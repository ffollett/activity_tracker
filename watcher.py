from ctypes import windll, create_unicode_buffer, c_ulong, c_char_p, byref
from time import sleep
from datetime import datetime
import sqlite3
import psutil
import os

conn = sqlite3.connect('windows.db')
c = conn.cursor()

def get_foreground_window_title():
    hWnd = windll.user32.GetForegroundWindow()
    length = windll.user32.GetWindowTextLengthW(hWnd)
    buf = create_unicode_buffer(length + 1)
    windll.user32.GetWindowTextW(hWnd, buf, length + 1)
    if buf.value:
        return buf.value
    else:
        return 'blank'

def get_window_info():
    """Get detailed window information including PID, executable name, and class"""
    hWnd = windll.user32.GetForegroundWindow()
    
    # Get window title
    length = windll.user32.GetWindowTextLengthW(hWnd)
    buf = create_unicode_buffer(length + 1)
    windll.user32.GetWindowTextW(hWnd, buf, length + 1)
    title = buf.value if buf.value else 'blank'
    
    # Get window class
    class_buf = create_unicode_buffer(256)
    windll.user32.GetClassNameW(hWnd, class_buf, 256)
    window_class = class_buf.value
    
    # Get process ID
    pid = c_ulong()
    windll.user32.GetWindowThreadProcessId(hWnd, byref(pid))
    process_id = pid.value
    
    # Get executable name from PID
    try:
        if process_id > 0:
            process = psutil.Process(process_id)
            exe_name = os.path.basename(process.exe())
        else:
            exe_name = 'unknown'
    except (psutil.NoSuchProcess, psutil.AccessDenied, Exception):
        exe_name = 'unknown'
    
    return title, window_class, process_id, exe_name

def create_table():
	c.execute('''CREATE TABLE IF NOT EXISTS windowtracking(
		title TEXT, 
		start TEXT, 
		window_class TEXT,
		pid INTEGER,
		exe_name TEXT
	)''')
	
	# Migrate existing table if it doesn't have the new columns
	c.execute("PRAGMA table_info(windowtracking)")
	columns = [col[1] for col in c.fetchall()]
	
	if 'window_class' not in columns:
		c.execute('ALTER TABLE windowtracking ADD COLUMN window_class TEXT DEFAULT ""')
	if 'pid' not in columns:
		c.execute('ALTER TABLE windowtracking ADD COLUMN pid INTEGER DEFAULT 0')
	if 'exe_name' not in columns:
		c.execute('ALTER TABLE windowtracking ADD COLUMN exe_name TEXT DEFAULT ""')
	
	conn.commit()

def add_data(title, start, window_class='', pid=0, exe_name=''):
	c.execute('INSERT INTO windowtracking(title, start, window_class, pid, exe_name) VALUES (?,?,?,?,?)',
			  (title, start, window_class, pid, exe_name))
	conn.commit()

def delete_data(title):
	c.execute(f'DELETE FROM windowtracking WHERE title="{title}"')
	conn.commit()

def get_latest_window():
    c.execute('SELECT * FROM windowtracking ORDER BY start DESC LIMIT 1')
    return c.fetchone()

window = ''
last_window = ''
create_table()
window = get_latest_window()

while True:
    if window:
        # there was an observation already
        last_window = window
        title, window_class, pid, exe_name = get_window_info()
        if last_window[0] != title:
            print(f"{datetime.now()}, {title} ({exe_name}) [PID: {pid}]")
            add_data(title, datetime.now(), window_class, pid, exe_name)
            window = (title,)
        sleep(3)
    else:
        # first run
        print("Starting a new table")
        title, window_class, pid, exe_name = get_window_info()
        add_data(title, datetime.now(), window_class, pid, exe_name)
        window = (title,)
        sleep(3)