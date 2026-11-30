<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="/"><xsl:for-each select="library/book[1]"><xsl:value-of select="count(../book[@year = current()/@year])"/>|<xsl:value-of select="generate-id() = generate-id(.)"/>|<xsl:value-of select="generate-id() = generate-id(../book[2])"/>|<xsl:value-of select="string-length(generate-id()) &gt; 0"/>|<xsl:value-of select="count(../book[author = current()/../book[2]/author])"/></xsl:for-each></xsl:template>
</xsl:stylesheet>
