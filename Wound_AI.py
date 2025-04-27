import streamlit as st
from PIL import Image
import tensorflow as tf
from keras.utils import img_to_array
import numpy as np
from openai import OpenAI
import pandas as pd
import os
import io

# Load labels from CSV
labels_csv_path = "./labels.csv"
if os.path.exists(labels_csv_path):
    try:
        labels_df = pd.read_csv(labels_csv_path, encoding='utf-8')
    except UnicodeDecodeError:
        labels_df = pd.read_csv(labels_csv_path, encoding='ISO-8859-1')
    if isinstance(labels_df, pd.DataFrame) and 'label' in labels_df.columns:
        class_labels = labels_df['label'].unique()
    else:
        st.error("Error: 'label' column not found in the DataFrame.")
        class_labels = None
else:
    st.error(f"Error: The file '{labels_csv_path}' does not exist.")
    class_labels = None

# Function to load and allocate the TFLite model
def load_tflite_model(model_path):
    try:
        interpreter = tf.lite.Interpreter(model_path=model_path)
        interpreter.allocate_tensors()
        return interpreter
    except Exception as e:
        st.error(f"Error loading TensorFlow Lite model: {e}")
        return None

# Load the TensorFlow Lite model
tflite_model_path = "./model_optimized.tflite"
if os.path.exists(tflite_model_path):
    interpreter = load_tflite_model(tflite_model_path)
else:
    st.error(f"Error: The model file '{tflite_model_path}' does not exist.")
    interpreter = None

# Function to preprocess the wound image and generate predictions
def preprocess_image(image_path, target_size=(224, 224)):
    img = Image.open(image_path)
    img = img.resize(target_size)
    img_array = np.array(img) / 255.0
    img_array = np.expand_dims(img_array, axis=0)
    return img_array.astype(np.float32)

def get_wound(image_path, interpreter, class_labels):
    if not interpreter:
        raise ValueError("Interpreter is not initialized")
    img_array = preprocess_image(image_path)
    interpreter.allocate_tensors()
    input_details = interpreter.get_input_details()
    output_details = interpreter.get_output_details()
    interpreter.set_tensor(input_details[0]['index'], img_array)
    interpreter.invoke()
    output_data = interpreter.get_tensor(output_details[0]['index'])
    predicted_index = np.argmax(output_data)
    predicted_label = class_labels[predicted_index]
    client = OpenAI(api_key="your_openai_api_key")
    completion = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that will help diagnose and treat wounds based on its urgency."},
            {"role": "user", "content": f"Give me the best remedies to solve this type of wound and the medical supplies required to treat it: {predicted_label}"}
        ]
    )
    return predicted_label, completion.choices[0].message.content

# Function to interact with the chatbot
def chat_with_bot(user_message):
    client = OpenAI(api_key="your_openai_api_key")
    completion = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that will answer additional questions about the wound diagnosis."},
            {"role": "user", "content": user_message}
        ]
    )
    return completion.choices[0].message.content

# Streamlit App Layout and Aesthetics
st.set_page_config(page_title="AI Wound Diagnosis", layout="centered", initial_sidebar_state="expanded")

# Sidebar Tabs
tab = st.sidebar.radio("Navigate", ["Diagnosis", "About the Product", "Research Paper", "Chatbot"])

# Main Layout and Title for the Diagnosis Tab
if tab == "Diagnosis":
    st.title("AI Wound Diagnosis and Treatment Recommendations")
    st.write("This app uses a deep learning model to diagnose wounds from images and provides GPT-based treatment suggestions.")
    col1, col2 = st.columns([2, 1])
    with col1:
        uploaded_file = st.file_uploader("Upload a wound image (JPG, PNG, or JPEG)", type=["jpg", "png", "jpeg"])
        if uploaded_file is not None:
            bytes_data = uploaded_file.read()
            image = Image.open(io.BytesIO(bytes_data))
            st.image(image, caption='Uploaded Image', use_container_width=True)
            image_path = "temp_image.jpg"
            with open(image_path, "wb") as f:
                f.write(bytes_data)
            with st.spinner("Processing image..."):
                if interpreter:
                    prediction, treatment = get_wound(image_path, interpreter, class_labels)
                    st.success(f"**Diagnosis:** {prediction}")
                    st.subheader("Recommended Treatment")
                    st.write(treatment)
    with col2:
        if class_labels is not None:
            st.info("Supported Wound Types:")
            for label in class_labels:
                st.write(f"- {label}")
    st.markdown("---")
    st.write("This project was developed by **Rishi** as part of ongoing research in AI-driven medical assistance.")

elif tab == "About the Product":
    st.title("About the Wound Diagnosis Product")
    st.write("This product leverages AI to assist in wound diagnosis and treatment recommendations.")

elif tab == "Research Paper":
    st.title("Research Paper")
    st.write("For more detailed information, findings, and methodologies, please refer to the research paper.")
    st.markdown("[Click here to view the research paper](https://link_to_your_research_paper)")

elif tab == "Chatbot":
    st.title("Wound Diagnosis Chatbot")
    st.write("Ask more questions about your wound diagnosis and treatment options.")
    user_input = st.text_input("Ask a question about the diagnosis or treatment:")
    if st.button("Send"):
        if user_input:
            with st.spinner("Chatbot is processing..."):
                response = chat_with_bot(user_input)
            st.write(f"**Chatbot:** {response}")
        else:
            st.warning("Please enter a question before clicking send.")
