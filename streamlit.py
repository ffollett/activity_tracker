import sqlite3
import streamlit as st
import numpy as np
from datetime import datetime, date, time
import pandas as pd

#Constants
sql_types = ['INTEGER', 'REAL', 'TEXT', 'BLOB']

#DB
conn = sqlite3.connect('windows.db')
c = conn.cursor()

#Functions
def view_all(limit=100):
	c.execute('SELECT * FROM windowtracking ORDER BY start DESC LIMIT ?', (limit,))
	data = c.fetchall()
	return data

def view_all_with_duration(limit=100):
	c.execute('''
	SELECT 
		title, 
		start, 
		window_class,
		pid,
		exe_name,
		(SELECT start FROM windowtracking w2 
		 WHERE w2.start > w1.start 
		 ORDER BY start ASC LIMIT 1) as end_time
	FROM windowtracking w1 
	ORDER BY start DESC 
	LIMIT ?
	''', (limit,))
	data = c.fetchall()
	
	# Calculate duration for each entry
	formatted_data = []
	for row in data:
		title, start, window_class, pid, exe_name, end_time = row
		start_dt = datetime.fromisoformat(start)
		
		if end_time:
			end_dt = datetime.fromisoformat(end_time)
		else:
			end_dt = datetime.now()
		
		duration = (end_dt - start_dt).total_seconds()
		duration_str = f"{int(duration // 3600)}h {int((duration % 3600) // 60)}m {int(duration % 60)}s"
		
		formatted_data.append({
			'Title': title,
			'Start': start,
			'Class': window_class,
			'PID': pid,
			'Executable': exe_name,
			'Duration': duration_str
		})
	
	return formatted_data

def view_all_titles():
	c.execute('SELECT DISTINCT title FROM windowtracking')
	data = c.fetchall()
	return data

def view_today_with_duration():
    today = datetime.today().strftime('%Y-%m-%d')
    c.execute(f'''
    SELECT 
        title, 
        start, 
        window_class,
        pid,
        exe_name,
        (SELECT start FROM windowtracking w2 
         WHERE w2.start > w1.start 
         ORDER BY start ASC LIMIT 1) as end_time
    FROM windowtracking w1 
    WHERE date(start)="{today}"
    ORDER BY start DESC
    ''')
    data = c.fetchall()
    
    # Calculate duration for each entry
    formatted_data = []
    for row in data:
        title, start, window_class, pid, exe_name, end_time = row
        start_dt = datetime.fromisoformat(start)
        
        if end_time:
            end_dt = datetime.fromisoformat(end_time)
        else:
            end_dt = datetime.now()
        
        duration = (end_dt - start_dt).total_seconds()
        duration_str = f"{int(duration // 3600)}h {int((duration % 3600) // 60)}m {int(duration % 60)}s"
        
        formatted_data.append({
            'Title': title,
            'Start': start,
            'Class': window_class,
            'PID': pid,
            'Executable': exe_name,
            'Duration': duration_str
        })
    
    return formatted_data

#search
def get_blog_by_title(title):
	c.execute(f'SELECT * FROM windowtracking WHERE title="{title}"')
	data = c.fetchall()
	return data

def add_data(title, start):
	c.execute('INSERT INTO windowtracking(title, start) VALUES (?,?)',(title, start))
	conn.commit()

# doesn't work currently
def add_col(name, dtype):
    c.execute('ALTER TABLE windowtracking ADD COLUMN ? ?',(name, dtype))
    conn.commit()

# untested but probably doesn't work for same reasons as add_col()
def rename_col(old_name, new_name):
    c.execute('ALTER TABLE windowtracking RENAME COLUMN ? TO ?', (old_name, new_name))
    conn.commit()

#delete
def delete_data():
	c.execute('DELETE FROM windowtracking')
	conn.commit()

# sidebar
menu = ['Home', 'Today', 'Add Record', 'Add Column']

choice = st.sidebar.selectbox("Menu",menu)
if st.sidebar.button("Purge db"):
    delete_data()

# Main Content
if choice == 'Home':
    st.subheader("Home")
    limit = st.number_input("Limit results", min_value=1, max_value=10000, value=100)
    result = view_all_with_duration(limit)
    
    if result:
        df = pd.DataFrame(result)
        st.dataframe(df, use_container_width=True)
    else:
        st.info("No data yet")
    
elif choice == 'Today':
    st.subheader("Today's Activity")
    result = view_today_with_duration()
    
    if result:
        df = pd.DataFrame(result)
        st.dataframe(df, use_container_width=True)
    else:
        st.info("No data for today yet")

elif choice == 'Add Record':
    st.subheader("Add a new record")
    new_title = st.text_input("New Title")
    new_date = st.date_input("Enter the Date")
    new_time = st.time_input("Enter the time")
    
    if st.button("Save Entry"):
        combined = datetime.combine(new_date, new_time)
        add_data(new_title, combined)
        
elif choice == 'Add Column':
    st.subheader("Add a new column to the database")
    new_col = st.text_input("Column name")
    new_col_type = st.selectbox("Column Type", sql_types)
    
    if st.button("Create Column"):
        add_col(new_col, new_col_type)
    