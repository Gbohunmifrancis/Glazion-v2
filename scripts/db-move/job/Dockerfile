FROM postgres:18
COPY run.sh main-schema.sql copy-legacy.sql /job/
RUN sed -i 's/\r$//' /job/run.sh && chmod +x /job/run.sh
ENTRYPOINT ["/job/run.sh"]
