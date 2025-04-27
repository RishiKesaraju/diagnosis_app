import streamlit as st
import PIL.Image
import tensorflow as tf
from keras.utils import load_img, img_to_array
import numpy as np
from openai import OpenAI
import pandas as pd
import os

# Path to your CSV file
labels_csv_path = "./labels.csv"  # Update this path according to your setup

# Load the labels from CSV
if os.path.exists(labels_csv_path):
    try:
        labels_df = pd.read_csv(labels_csv_path, encoding='utf-8')
    except UnicodeDecodeError:
        labels_df = pd.read_csv(labels_csv_path, encoding='ISO-8859-1')
    if isinstance(labels_df, pd.DataFrame):
        if 'label' in labels_df.columns:
            class_labels = labels_df['label'].unique()
        else:
            print("Error: 'label' column not found in the DataFrame.")
            class_labels = None
    else:
        print("Error: labels_df is not a valid DataFrame.")
        class_labels = None
else:
    print(f"Error: The file '{labels_csv_path}' does not exist.")
    class_labels = None

# Function to load and allocate the TFLite model
def load_tflite_model(model_path):
    try:
        interpreter = tf.lite.Interpreter(model_path=model_path)
        interpreter.allocate_tensors()
        return interpreter
    except Exception as e:
        print(f"Error loading TensorFlow Lite model: {e}")
        return None

# Load the TensorFlow Lite model
tflite_model_path = "./model_optimized.tflite"
if os.path.exists(tflite_model_path):
    interpreter = load_tflite_model(tflite_model_path)
else:
    print(f"Error: The model file '{tflite_model_path}' does not exist.")
    interpreter = None

if interpreter is None:
    print("Failed to load the TFLite model.")
else:
    print("Model loaded successfully!")

# Function to preprocess the wound image and generate predictions
def preprocess_image(image_path, target_size=(224, 224)):
    img = PIL.Image.open(image_path)
    img = img.resize(target_size)
    img_array = np.array(img)
    img_array = img_array / 255.0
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

    # GPT-3.5 integration for wound diagnosis and treatment
    client = OpenAI(api_key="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")
    completion = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that will help diagnose and treat wounds based on its urgency."},
            {"role": "user", "content": f"Give me the best remedies to solve this type of wound and the medical supplies required to treat it: {predicted_label}"}
        ]
    )
    return predicted_label, completion.choices[0].message.content

def chat_with_bot(user_message):
    client = OpenAI(api_key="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")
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

# Diagnosis Tab
if tab == "Diagnosis":
    st.title("AI Wound Diagnosis and Treatment Recommendations")
    st.write("This app uses a deep learning model to diagnose wounds from images and provides GPT-based treatment suggestions.")

    col1, col2 = st.columns([2, 1])

    with col1:
        uploaded_file = st.file_uploader("Upload a wound image (JPG, PNG, or JPEG)", type=["jpg", "png", "jpeg"])
        if uploaded_file is not None:
            # Open the image directly
            image = PIL.Image.open(uploaded_file)

            # Display the image
            st.image(image, caption='Uploaded Image', use_container_width=True)

            # Save the image to disk
            image_path = "temp_image.jpg"
            with open(image_path, "wb") as f:
                f.write(uploaded_file.getvalue())

            st.success(f"Image saved to {image_path}")

            with st.spinner("Processing image..."):
                if interpreter:
                    prediction, treatment = get_wound(image_path, interpreter, class_labels)
                    st.success(f"**Diagnosis:** {prediction}")
                    st.subheader("Recommended Treatment")
                    st.write(treatment)

    with col2:
        st.info("Supported Wound Types:")
        if class_labels is not None:
            for label in class_labels:
                st.write(f"- {label}")

    st.markdown("---")
    st.write("This project was developed by **Rishi** as part of ongoing research in AI-driven medical assistance.")

# About the Product Tab
elif tab == "About the Product":
    st.title("About the Wound Diagnosis Product")
    st.write("""
    This AI-powered tool helps healthcare professionals by providing preliminary wound diagnosis and treatment suggestions based on uploaded images.
    It leverages deep learning models for classification and GPT models for generating treatment plans.
    """)

# Research Paper Tab
elif tab == "Research Paper":
    st.title("Research Paper")
    st.write("For more detailed information, findings, and methodologies, please refer to the research paper.")
    st.markdown("[Click here to view the research paper](https://link_to_your_research_paper)")

# Chatbot Tab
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
